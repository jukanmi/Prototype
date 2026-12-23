using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Prototype
{
    /// <summary>기록을 설문 묶음 순서의 글(<see cref="Describe"/>)과 표(<see cref="Export"/>)로 바꾼다. 전부 순수 함수다.</summary>
    public static class PlayLogReport
    {
        /// <summary>초반 난이도 문항이 묻는 층.</summary>
        public const int EarlyFloors = 2;

        public const string PlayersFile = "summary_players.csv";
        public const string NodesFile = "summary_nodes.csv";

        // ── 화면에 보이는 글 ─────────────────────────────

        public static string Describe(PlaySession session)
        {
            PlayStats t = session.Total();
            List<PlayNode> early = Early(session);
            var b = new StringBuilder();

            Head(b, "1. 전투 재미");
            b.AppendLine($"자동 스킬 {t.autoSkills}번 (평타 {t.swings}번 · {Ratio(t.autoSkills, t.swings)})   피해 비중 {Ratio(t.autoSkillDamage, t.partyDamage)}");
            b.AppendLine($"많이 나간 스킬  {Top(t.autoSkillNames)}");
            b.AppendLine($"총공격 {t.assaults}번   피해 비중 {Ratio(t.assaultDamage, t.partyDamage)}   준비됐는데 안 쓴 시간 {t.gaugeIdleSeconds:0}초");
            b.AppendLine($"편성 창 {t.assaultEdits}번 열어 {t.assaultChanges}번 바꿈   머문 시간 {t.assaultEditSeconds:0}초");

            Head(b, "2. 조작감 · 시인성");
            b.AppendLine($"평타 입력 {t.attackPresses}번   반응 {Delay(t)}   안 나간 입력 {Ratio(t.attackMissed, t.attackPresses)}   끊긴 프레임 {Ratio(t.slowFrames, t.frames)}");
            b.AppendLine($"대시 {t.dashes}번 · 패링 {t.parries}번 · 점프 {t.jumps}번");
            b.AppendLine($"적 공격 {t.enemyAttacks}번 중 맞음 {t.enemyAttacksHit}번   안 맞음 {Ratio(t.enemyAttacks - t.enemyAttacksHit, t.enemyAttacks)}   " +
                         $"평균 전조 {Average(t.telegraphSum, t.enemyAttacks)}초 · {PlayLogRecorder.ShortTelegraph:0.0}초 미만 {t.shortTelegraphs}번");
            b.AppendLine($"강인도를 깎은 적 {t.guardTargets}명   그로기 {t.guardBreaks}번");

            Head(b, "3. 편의성");
            b.AppendLine($"얻은 스크롤 {t.scrollsGained.Sum(i => i.count)}개   발동한 스크롤  {Top(t.scrolls)}");
            b.AppendLine($"유물 교체 창 {t.relicSwapOpens}번 열어 {t.relicSwaps}번 바꿈   머문 시간 {t.relicSwapSeconds:0}초");
            b.AppendLine($"상점 창 {t.shopVisits}번 열어 {t.shopItems.Sum(i => i.count)}개 구매 ({t.shopGold}골드)   머문 시간 {t.shopSeconds:0}초");

            Head(b, "4. 난이도 · 템포");
            b.AppendLine($"1~{EarlyFloors}층 전투 {early.Count}번   패배 {early.Count(n => n.result == PlayNode.Defeated)}번   " +
                         $"클리어 평균 {Average(Cleared(early).Sum(n => n.seconds), Cleared(early).Count)}초   받은 피해 평균 {Average(early.Sum(n => n.stats.damageTaken), early.Count)}");
            for (int i = 0; i < session.runs.Count; i++)
            {
                PlayRun r = session.runs[i];
                b.AppendLine($"{i + 1}번째 판  {r.result}   {r.ReachedFloor}/{r.floorCount}층   {Clock(r.seconds)}");
            }

            return b.ToString().TrimEnd();
        }

        private static void Head(StringBuilder b, string title)
        {
            if (b.Length > 0) b.AppendLine();
            b.AppendLine($"<b>{title}</b>");
        }

        // ── 표 ──────────────────────────────────────────

        /// <summary>폴더의 기록을 모아 참가자별 · 칸별 표 두 장을 쓴다. 읽은 참가자 수를 돌려준다.</summary>
        public static int Export(string folder)
        {
            List<PlaySession> all = PlayLog.LoadAll(folder);
            if (all.Count == 0) return 0;

            // 엑셀이 한글을 깨뜨리지 않게 BOM을 붙인다.
            File.WriteAllText(Path.Combine(folder, PlayersFile), PlayersCsv(all), new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(folder, NodesFile), NodesCsv(all), new UTF8Encoding(true));
            return all.Count;
        }

        /// <summary>참가자 한 명에 한 줄. 첫 칸의 코드로 설문 응답 표와 잇는다.</summary>
        public static string PlayersCsv(IEnumerable<PlaySession> sessions)
        {
            var b = new StringBuilder();
            Row(b, new[] { "코드", "시작", "버전", "판 수", "클리어한 판", "최고 층", "평균 판 시간(초)",
                           "초반 전투 수", "초반 패배 수", "초반 클리어 평균(초)" }.Concat(Columns.Select(c => c.name)));

            foreach (PlaySession s in sessions)
            {
                PlayStats t = s.Total();
                List<PlayNode> early = Early(s);

                Row(b, new[]
                {
                    s.code, s.startedAt, s.version,
                    Num(s.runs.Count),
                    Num(s.runs.Count(r => r.result == PlayNode.Cleared)),
                    Num(s.runs.Count > 0 ? s.runs.Max(r => r.ReachedFloor) : 0),
                    Div(s.runs.Sum(r => r.seconds), s.runs.Count),
                    Num(early.Count),
                    Num(early.Count(n => n.result == PlayNode.Defeated)),
                    Div(Cleared(early).Sum(n => n.seconds), Cleared(early).Count),
                }.Concat(Columns.Select(c => c.read(t))));
            }

            return b.ToString();
        }

        /// <summary>들어간 칸 하나에 한 줄. 층별 난이도를 볼 때 쓴다.</summary>
        public static string NodesCsv(IEnumerable<PlaySession> sessions)
        {
            var b = new StringBuilder();
            Row(b, new[] { "코드", "판", "층", "종류", "씬", "시도", "결과", "시간(초)", "끝날 때 체력" }
                .Concat(Columns.Select(c => c.name)));

            foreach (PlaySession s in sessions)
                for (int i = 0; i < s.runs.Count; i++)
                    foreach (PlayNode n in s.runs[i].nodes)
                        Row(b, new[]
                        {
                            s.code, Num(i + 1), Num(n.floor), KindLabel(n.kind), n.scene, Num(n.attempt), n.result,
                            Num(n.seconds), Num(n.heroHpAtEnd),
                        }.Concat(Columns.Select(c => c.read(n.stats))));

            return b.ToString();
        }

        /// <summary>두 표가 같이 쓰는 칸. 비율은 0~1이고, 나눌 것이 없으면 빈칸이다.</summary>
        private static readonly (string name, Func<PlayStats, string> read)[] Columns =
        {
            ("평타 수", t => Num(t.swings)),
            ("자동 스킬 수", t => Num(t.autoSkills)),
            ("자동 스킬 피해 비중", t => Div(t.autoSkillDamage, t.partyDamage)),
            ("자동 스킬 종류", t => Names(t.autoSkillNames)),
            ("총공격 수", t => Num(t.assaults)),
            ("총공격 피해 비중", t => Div(t.assaultDamage, t.partyDamage)),
            ("총공격 안 쓴 시간(초)", t => Num(t.gaugeIdleSeconds)),
            ("편성 창 연 횟수", t => Num(t.assaultEdits)),
            ("편성 바꾼 횟수", t => Num(t.assaultChanges)),
            ("편성 창 시간(초)", t => Num(t.assaultEditSeconds)),
            ("평타 입력 수", t => Num(t.attackPresses)),
            ("평타 반응 평균(초)", t => Div(t.attackDelaySum, t.attackDelayCount)),
            ("안 나간 입력 비율", t => Div(t.attackMissed, t.attackPresses)),
            ("끊긴 프레임 비율", t => Div(t.slowFrames, t.frames)),
            ("대시 수", t => Num(t.dashes)),
            ("점프 수", t => Num(t.jumps)),
            ("패링 수", t => Num(t.parries)),
            ("적 공격 수", t => Num(t.enemyAttacks)),
            ("맞은 비율", t => Div(t.enemyAttacksHit, t.enemyAttacks)),
            ("평균 전조(초)", t => Div(t.telegraphSum, t.enemyAttacks)),
            ("짧은 전조 수", t => Num(t.shortTelegraphs)),
            ("맞은 횟수", t => Num(t.hitsTaken)),
            ("받은 피해", t => Num(t.damageTaken)),
            ("강인도 깎은 적", t => Num(t.guardTargets)),
            ("그로기 수", t => Num(t.guardBreaks)),
            ("얻은 스크롤", t => Names(t.scrollsGained)),
            ("발동한 스크롤", t => Names(t.scrolls)),
            ("유물 교체 창 연 횟수", t => Num(t.relicSwapOpens)),
            ("유물 바꾼 횟수", t => Num(t.relicSwaps)),
            ("유물 교체 창 시간(초)", t => Num(t.relicSwapSeconds)),
            ("상점 연 횟수", t => Num(t.shopVisits)),
            ("상점 시간(초)", t => Num(t.shopSeconds)),
            ("산 것", t => Names(t.shopItems)),
            ("쓴 골드", t => Num(t.shopGold)),
            ("이벤트 선택", t => Names(t.eventChoices)),
            ("넘긴 웨이브", t => Num(t.waves)),
        };

        // ── 부품 ────────────────────────────────────────

        private static string KindLabel(string kind)
            => Enum.TryParse(kind, out MapNodeKind k) ? RunMapViewRules.KindLabel(k) : kind;

        private static List<PlayNode> Early(PlaySession s)
            => s.runs.SelectMany(r => r.nodes).Where(n => n.IsFight && n.floor <= EarlyFloors).ToList();

        private static List<PlayNode> Cleared(List<PlayNode> nodes)
            => nodes.Where(n => n.result == PlayNode.Cleared).ToList();

        private static string Ratio(float part, float whole) => whole > 0f ? $"{part / whole:0%}" : "-";
        private static string Average(float sum, int count) => count > 0 ? $"{sum / count:0.0}" : "-";
        private static string Delay(PlayStats t) => t.attackDelayCount > 0 ? $"{t.attackDelaySum / t.attackDelayCount * 1000f:0}ms" : "-";
        private static string Clock(float seconds) => $"{(int)seconds / 60}분 {(int)seconds % 60}초";

        private static string Top(List<NamedCount> list)
            => list.Count == 0 ? "없음" : string.Join(" · ", list.OrderByDescending(n => n.count).Take(5).Select(n => $"{n.name} {n.count}"));

        private static string Names(List<NamedCount> list)
            => string.Join(" / ", list.OrderByDescending(n => n.count).Select(n => $"{n.name} {n.count}"));

        /// <summary>쉼표를 소수점으로 쓰는 PC에서도 같은 표가 나오게 문화권을 고정한다.</summary>
        private static string Num(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string Div(float part, float whole) => whole > 0f ? Num(part / whole) : "";

        private static void Row(StringBuilder b, IEnumerable<string> cells)
            => b.Append(string.Join(",", cells.Select(Cell))).Append("\r\n");

        private static string Cell(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}
