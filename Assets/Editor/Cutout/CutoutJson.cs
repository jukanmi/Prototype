using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Prototype.EditorTools
{
    /// <summary>
    /// Spine JSON을 읽는 최소 파서. 객체는 <c>Dictionary&lt;string, object&gt;</c>, 배열은 <c>List&lt;object&gt;</c>,
    /// 수는 <c>double</c>, 그 밖은 <c>string · bool · null</c>로 나온다.
    ///
    /// <c>JsonUtility</c>를 못 쓰는 이유: Spine은 키가 곧 이름인 사전 모양(<c>"bones": { "hip": {…} }</c>)이라
    /// 고정 필드 클래스로 받을 수 없다. 패키지(Newtonsoft)에 기대면 에디터 어셈블리 참조가 하나 더 생긴다.
    /// </summary>
    public static class CutoutJson
    {
        public static object Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            int i = 0;
            object value = ReadValue(text, ref i);
            SkipSpace(text, ref i);
            if (i < text.Length) throw Error(text, i, "값 뒤에 남는 글자가 있다");
            return value;
        }

        private static object ReadValue(string s, ref int i)
        {
            SkipSpace(s, ref i);
            if (i >= s.Length) throw Error(s, i, "값이 없다");

            char c = s[i];
            if (c == '{') return ReadObject(s, ref i);
            if (c == '[') return ReadArray(s, ref i);
            if (c == '"') return ReadString(s, ref i);
            if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber(s, ref i);
            if (Match(s, ref i, "true")) return true;
            if (Match(s, ref i, "false")) return false;
            if (Match(s, ref i, "null")) return null;
            throw Error(s, i, $"알 수 없는 글자 '{c}'");
        }

        private static Dictionary<string, object> ReadObject(string s, ref int i)
        {
            var result = new Dictionary<string, object>();
            i++; // {
            SkipSpace(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return result; }

            while (true)
            {
                SkipSpace(s, ref i);
                if (i >= s.Length || s[i] != '"') throw Error(s, i, "키는 문자열이어야 한다");
                string key = ReadString(s, ref i);

                SkipSpace(s, ref i);
                if (i >= s.Length || s[i] != ':') throw Error(s, i, "':'가 없다");
                i++;

                result[key] = ReadValue(s, ref i);

                SkipSpace(s, ref i);
                if (i >= s.Length) throw Error(s, i, "객체가 안 닫혔다");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return result; }
                throw Error(s, i, "',' 또는 '}'가 와야 한다");
            }
        }

        private static List<object> ReadArray(string s, ref int i)
        {
            var result = new List<object>();
            i++; // [
            SkipSpace(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return result; }

            while (true)
            {
                result.Add(ReadValue(s, ref i));

                SkipSpace(s, ref i);
                if (i >= s.Length) throw Error(s, i, "배열이 안 닫혔다");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return result; }
                throw Error(s, i, "',' 또는 ']'가 와야 한다");
            }
        }

        private static string ReadString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // "
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }

                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw Error(s, i, "\\u 뒤 네 자리가 모자라다");
                        sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: throw Error(s, i, $"알 수 없는 이스케이프 '\\{e}'");
                }
            }
            throw Error(s, i, "문자열이 안 닫혔다");
        }

        private static double ReadNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static bool Match(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
            i += word.Length;
            return true;
        }

        private static void SkipSpace(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static FormatException Error(string s, int i, string why)
            => new FormatException($"JSON {i}번째 글자: {why}");

        // ── 읽기 도우미 ─────────────────────────────────

        public static Dictionary<string, object> Obj(object o, string key)
            => o is Dictionary<string, object> d && d.TryGetValue(key, out object v) ? v as Dictionary<string, object> : null;

        public static List<object> Arr(object o, string key)
            => o is Dictionary<string, object> d && d.TryGetValue(key, out object v) ? v as List<object> : null;

        public static float Num(object o, string key, float fallback = 0f)
            => o is Dictionary<string, object> d && d.TryGetValue(key, out object v) && v is double n ? (float)n : fallback;

        public static string Str(object o, string key)
            => o is Dictionary<string, object> d && d.TryGetValue(key, out object v) ? v as string : null;

        public static bool Has(object o, string key)
            => o is Dictionary<string, object> d && d.ContainsKey(key);
    }
}
