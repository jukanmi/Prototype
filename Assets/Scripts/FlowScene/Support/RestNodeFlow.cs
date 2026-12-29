using System.Collections.Generic;

namespace Prototype
{
    /// <summary>모닥불 휴식 흐름 — 처음 한 번 <see cref="RestRules.Apply"/>로 회복하고 대화창에 결과를 띄운다.</summary>
    internal sealed class RestNodeFlow
    {
        private bool rested;

        public void Rest(RestData rest, IReadOnlyList<PartyMemberData> roster)
        {
            string line;
            if (!rested)
            {
                rested = true;
                PartyBodies.Capture();
                RestOutcome outcome = RestRules.Apply(RunProgression.Current, rest, roster, MetaProgression.Current);
                PartyBodies.Restore();

                line = "모닥불 앞에서 숨을 고른다.\n" + UiText.Kw($"파티 전원의 체력이 {outcome.HealRatio:0%} 회복됐다.");
                foreach (ScrollData s in outcome.UsedScrolls)
                    line += "\n" + UiText.Kw($"{s.Label} — 최대 체력 +{s.Sum(ScrollStat.MaxHealth):0}");
            }
            else
            {
                line = "불씨가 아직 따뜻하다. 이미 충분히 쉬었다.";
            }

            Interactable who = Interactable.Current;
            DialogueWindow.Open(who != null ? who.Label : "모닥불", new[] { line });
        }
    }
}
