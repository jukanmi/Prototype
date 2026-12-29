using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 아래층 코드가 위층 타입을 직접 쓰지 않는가 — 소스를 읽어 찾는다. 층 순서는 <see cref="Layers"/>가 정한다.
    ///
    /// 폴더를 asmdef로 안 쪼갠 동안은 컴파일러가 이 규칙을 못 막는다. 걸렸으면 셋 중 하나로 끊는다 —
    /// 타입을 아래층으로 옮기기 · 아래층에 인터페이스 두기(<see cref="BattleVfxSink"/>) · 이벤트로 알리기.
    ///
    /// <b>이름으로 찾는다.</b> 보간 문자열 안의 참조는 못 보고, 타입과 이름이 같은 속성은 오탐이 된다(<see cref="NotTypes"/>).
    /// </summary>
    public class LayerDependencyTests
    {
        /// <summary>
        /// 폴더 → 층. 낮을수록 아래다. 새 폴더를 만들면 여기에 적는다.
        ///
        /// Vfx가 맨 위인 이유 — 연출을 갈아 끼울 때 Vfx 폴더만 바꾸면 되게 하려고. 아래층은 창구(<see cref="BattleVfxSink"/>)로만 알린다.
        /// Input이 Control보다 아래인 이유 — 장치 입력은 게임 규칙을 몰라야 하고, 조작(<see cref="PlayerPilot"/>)이 그것을 읽는다.
        /// </summary>
        private static readonly Dictionary<string, float> Layers = new Dictionary<string, float>
        {
            { "Core", 0f }, { "Stats", 0f }, { "StateMachine", 0f },
            { "Entities", 1f },
            { "Input", 1.5f },
            { "Skill", 2f },
            { "Characters", 3f }, { "Control", 3f }, { "AI", 3f },
            { "Stage", 4f },
            { "Party", 4.5f },
            { "Progression", 5f },
            { "Battle", 6f }, { "Deck", 6f },
            { "FlowScene", 9f },
            { "Vfx", 10f },
        };

        /// <summary>
        /// 이 검사를 만들 때 이미 있던 위반. <b>늘리지 않는다</b> — 고치면 줄을 지운다(안 지우면 테스트가 알려 준다).
        /// </summary>
        private static readonly string[] Known =
        {
            "Battle/Components/UI/RebindUI.cs → NodeWindows",
            "Battle/Components/UI/RecentHitEnemyHUD.cs → EnemyStateLabel",
            "Battle/Components/UI/StageResultUI.cs → NodeWindows",
            "Battle/Support/SkillLogModel.cs → CombatStateVisuals",
            "Entities/Components/EntityAnimator.cs → SkillData",
            "Entities/Combat/Support/CombatEvents.cs → SkillData",
            "Progression/Support/CardOffer.cs → SkillCutinUI",
        };

        /// <summary>타입이 아니라 이름만 같은 것.</summary>
        private static readonly string[] NotTypes =
        {
            "Entities/Components/Entity.cs → Control",   // IControl 을 담는 속성 이름
        };

        // ── 실제 소스 ───────────────────────────────────

        [Test]
        public void Scripts_DoNotReferenceUpperLayers()
        {
            List<Violation> fresh = Scan(ReadScripts())
                .Where(v => !Known.Contains(v.Key) && !NotTypes.Contains(v.Key)).ToList();

            Assert.That(fresh, Is.Empty,
                        "아래층이 위층 타입을 직접 쓴다 — 옮기기 · 인터페이스 · 이벤트로 끊을 것:\n" +
                        string.Join("\n", fresh));
        }

        [Test]
        public void ExceptionLists_HaveNoStaleEntries()
        {
            var found = new HashSet<string>(Scan(ReadScripts()).Select(v => v.Key));

            Assert.That(Known.Concat(NotTypes).Where(k => !found.Contains(k)), Is.Empty,
                        "이미 사라진 예외다 — 목록에서 지울 것.");
        }

        [Test]
        public void EveryScriptFolder_HasLayer()
        {
            IEnumerable<string> folders = Directory.GetDirectories(ScriptsRoot).Select(Path.GetFileName);

            Assert.That(folders.Where(f => !Layers.ContainsKey(f)), Is.Empty,
                        "층이 없는 폴더다 — Layers 에 적을 것.");
        }

        // ── 검사기 자체 ─────────────────────────────────

        [Test]
        public void Scan_ReportsUpwardReference_WithFileAndLine()
        {
            List<Violation> found = ScanPair("class Body\n{\n    void Dash() => Ghost.Play();\n}");

            Assert.That(found.Select(v => v.ToString()), Is.EqualTo(new[] { "Entities/Body.cs:5 → Ghost (Vfx)" }));
        }

        [Test]
        public void Scan_AllowsDownwardReference()
        {
            var sources = new Dictionary<string, string>
            {
                { "Entities/Body.cs", "namespace Prototype\n{\nclass Body { }\n}" },
                { "Vfx/Ghost.cs", "namespace Prototype\n{\nclass Ghost { Body body; }\n}" },
            };

            Assert.That(Scan(sources), Is.Empty);
        }

        [TestCase("class Body { } // Ghost", TestName = "Scan_Ignores_LineComment")]
        [TestCase("/* Ghost */ class Body { }", TestName = "Scan_Ignores_BlockComment")]
        [TestCase("class Body { string s = \"Ghost\"; }", TestName = "Scan_Ignores_String")]
        [TestCase("enum Kind { Ghost }", TestName = "Scan_Ignores_EnumMember")]
        [TestCase("class Body { int n = other.Ghost; }", TestName = "Scan_Ignores_MemberAccess")]
        public void Scan_IgnoresNonReferences(string code) => Assert.That(ScanPair(code), Is.Empty);

        [Test]
        public void Scan_SeesNamespaceQualifiedReference()
            => Assert.That(ScanPair("class Body { Prototype.Ghost g; }"), Has.Count.EqualTo(1));

        /// <summary>아래층 코드 한 조각을, 위층(Vfx)에 <c>Ghost</c>가 있는 채로 검사한다.</summary>
        private static List<Violation> ScanPair(string lower) => Scan(new Dictionary<string, string>
        {
            { "Entities/Body.cs", "namespace Prototype\n{\n" + lower + "\n}" },
            { "Vfx/Ghost.cs", "namespace Prototype\n{\nclass Ghost { }\n}" },
        });

        // ── 검사기 ──────────────────────────────────────

        private readonly struct Violation
        {
            private readonly string file;
            private readonly int line;
            private readonly string type;
            private readonly string owner;

            public Violation(string file, int line, string type, string owner)
            {
                this.file = file;
                this.line = line;
                this.type = type;
                this.owner = owner;
            }

            /// <summary>예외 목록과 대조하는 이름. 줄 번호는 코드가 조금만 움직여도 바뀌어 뺀다.</summary>
            public string Key => $"{file} → {type}";

            public override string ToString() => $"{file}:{line} → {type} ({owner})";
        }

        private static readonly Regex CommentOrLiteral = new Regex(
            @"//[^\n]*|/\*.*?\*/|(?:\$@|@\$?)""(?:""""|[^""])*""|\$?""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])+'",
            RegexOptions.Compiled | RegexOptions.Singleline);

        private static readonly Regex EnumBody = new Regex(@"(?<=\benum\s+\w+[^{;]*\{)[^}]*", RegexOptions.Compiled);

        private static readonly Regex Declaration = new Regex(
            @"\b(?:class|struct|interface|enum)\s+(?<name>\w+)|\bdelegate\s+[\w<>\[\], .]+?\s+(?<name>\w+)\s*[(<]",
            RegexOptions.Compiled);

        /// <summary>앞에 점이 붙은 이름은 남의 멤버라 건너뛴다. <c>Prototype.</c>만은 네임스페이스다.</summary>
        private static readonly Regex Name = new Regex(@"(?<![\w.]|\.\s)[A-Za-z_]\w*|(?<=\bPrototype\.)\w+", RegexOptions.Compiled);

        private static string ScriptsRoot => Path.Combine(Application.dataPath, "Scripts");

        private static Dictionary<string, string> ReadScripts()
        {
            string root = ScriptsRoot;
            var sources = new Dictionary<string, string>();

            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                sources[file.Substring(root.Length + 1).Replace('\\', '/')] = File.ReadAllText(file);

            Assert.That(sources.Count, Is.GreaterThan(100), "검사 범위의 경로가 바뀌어 거의 안 읽었다.");
            return sources;
        }

        /// <param name="sources">Assets/Scripts 기준 경로 → 소스.</param>
        private static List<Violation> Scan(Dictionary<string, string> sources)
        {
            var code = new Dictionary<string, string>();
            var owners = new Dictionary<string, string>();   // 타입 → 선언된 폴더(여럿이면 가장 아래층)

            foreach (KeyValuePair<string, string> s in sources)
            {
                string folder = s.Key.Split('/')[0];
                if (!Layers.ContainsKey(folder)) continue;   // AssemblyInfo.cs · 층 없는 폴더(다른 테스트가 잡는다)

                string text = EnumBody.Replace(CommentOrLiteral.Replace(s.Value, Blank), Blank);
                code[s.Key] = text;

                foreach (string type in TopLevelTypes(text))
                    if (!owners.TryGetValue(type, out string other) || Layers[folder] < Layers[other])
                        owners[type] = folder;
            }

            var found = new List<Violation>();
            foreach (KeyValuePair<string, string> c in code.OrderBy(c => c.Key, StringComparer.Ordinal))
            {
                float layer = Layers[c.Key.Split('/')[0]];
                string[] lines = c.Value.Split('\n');

                for (int i = 0; i < lines.Length; i++)
                    foreach (Match m in Name.Matches(lines[i]))
                        if (owners.TryGetValue(m.Value, out string owner) && Layers[owner] > layer)
                            found.Add(new Violation(c.Key, i + 1, m.Value, owner));
            }

            return found;
        }

        /// <summary>중첩 타입은 뺀다 — <c>Entry</c> · <c>Row</c> 같은 흔한 이름이 폴더마다 있어 오탐이 된다.</summary>
        private static IEnumerable<string> TopLevelTypes(string text)
        {
            int top = Regex.IsMatch(text, @"\bnamespace\s+[\w.]+\s*\{") ? 1 : 0;
            int depth = 0;
            int at = 0;

            foreach (Match m in Declaration.Matches(text))
            {
                for (; at < m.Index; at++)
                {
                    if (text[at] == '{') depth++;
                    else if (text[at] == '}') depth--;
                }

                if (depth == top) yield return m.Groups["name"].Value;
            }
        }

        /// <summary>줄 번호가 안 밀리게 줄바꿈만 남기고 공백으로 지운다.</summary>
        private static string Blank(Match m) => Regex.Replace(m.Value, @"[^\n]", " ");
    }
}
