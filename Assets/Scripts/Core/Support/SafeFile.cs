using System.IO;
using System.Text;

namespace Prototype
{
    /// <summary>
    /// 쓰다가 꺼져도 깨지지 않는 파일 쓰기. 옆의 임시 파일에 다 쓴 뒤 한 번에 바꿔 끼운다 —
    /// 어느 순간에 꺼져도 원래 파일은 예전 내용 전체이거나 새 내용 전체다.
    /// </summary>
    public static class SafeFile
    {
        public const string TempSuffix = ".tmp";

        /// <summary>실패하면 예외를 던지고, 원래 파일은 그대로다.</summary>
        public static void WriteAllText(string path, string text)
        {
            string temp = path + TempSuffix;

            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write))
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);

                // 디스크까지 내린 뒤에 바꿔야 한다. 안 그러면 바꿔 끼운 파일이 빈 채로 남을 수 있다.
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
