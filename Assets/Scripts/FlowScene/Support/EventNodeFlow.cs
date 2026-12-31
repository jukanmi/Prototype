using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 이벤트 노드 흐름 — 처음 말을 걸 때 이벤트를 하나 뽑아 두고, 고른 뒤에는 결과만 다시 보여 준다.
    /// 싸우는 선택지를 고르면 결과 대화가 닫힌 뒤 <see cref="NodeFightFlow"/>로 넘길 선택지를 예약한다.
    /// </summary>
    internal sealed class EventNodeFlow
    {
        private RunEventData eventAsset;
        private string[] eventResult;
        private RunEventChoice? pendingFight;

        public bool HasPendingFight => pendingFight.HasValue;

        public void Open(RunEventData[] candidates, IReadOnlyList<PartyMemberData> roster, Object context)
        {
            Interactable who = Interactable.Current;
            string speaker = who != null ? who.Label : "이벤트";
            Npc face = who != null ? who.GetComponent<Npc>() : null;

            if (eventResult != null)
            {
                DialogueWindow.Open(speaker, eventResult, null, face);
                return;
            }

            if (eventAsset == null)
            {
                eventAsset = RunEventRules.Pick(candidates, () => Random.value);
                if (eventAsset == null) Debug.LogError($"[Node] {context.name}: 이벤트 후보가 비어 있다.", context);
            }

            if (eventAsset == null || eventAsset.ChoiceCount == 0)
            {
                DialogueWindow.Open(speaker, new[] { "(이벤트가 비어 있다)" }, null, face);
                return;
            }

            // 고르기 전에 몸 → 기록. 선택지가 바꾸는 체력이 지금 몸에서 출발해야 한다.
            PartyBodies.Capture();

            int gold = RunProgression.Current.Gold;
            var options = new List<DialogueChoice>(eventAsset.choices.Length);
            foreach (RunEventChoice c in eventAsset.choices)
            {
                if (RunEventRules.LacksSkillToRemove(in c, RunProgression.Current))
                {
                    options.Add(new DialogueChoice($"{c.label}  (삭제할 스킬 없음)", false));
                    continue;
                }

                bool can = RunEventRules.CanChoose(in c, gold);
                options.Add(new DialogueChoice(can ? c.label : $"{c.label}  (골드 {-c.goldDelta} 필요)", can));
            }

            DialogueWindow.Ask(speaker, eventAsset.body, options,
                               i => OnEventPicked(i, roster, speaker, face, context), face, $"골드 {gold}");
        }

        /// <summary>결과 대화가 닫혔을 때 예약된 싸움 선택지를 꺼낸다.</summary>
        public bool TryTakePendingFight(out RunEventChoice choice)
        {
            if (!pendingFight.HasValue || DialogueWindow.IsOpen)
            {
                choice = default;
                return false;
            }

            choice = pendingFight.Value;
            pendingFight = null;
            return true;
        }

        /// <summary>
        /// 선택지를 골랐다. 스킬을 지우는 선택지면 어느 것인지 먼저 묻는다 — 취소하면 고르지 않은 것이라
        /// 골드도 안 나가고, 다시 말을 걸면 선택지가 그대로 있다.
        /// </summary>
        private void OnEventPicked(int index, IReadOnlyList<PartyMemberData> roster,
                                   string speaker, Npc face, Object context)
        {
            RunEventChoice choice = eventAsset.choices[index];
            if (!choice.removeSkill || choice.fight)
            {
                ApplyChoice(choice, null, roster, speaker, face, context);
                return;
            }

            SkillRemoveWindow.Open(skill =>
            {
                if (skill != null) ApplyChoice(choice, skill, roster, speaker, face, context);
            });
        }

        private void ApplyChoice(RunEventChoice choice, string removed, IReadOnlyList<PartyMemberData> roster,
                                 string speaker, Npc face, Object context)
        {
            SkillData granted = null;
            if (!choice.fight && !RunEventRules.Apply(in choice, RunProgression.Current, roster, NodeWindows.AvailableSkills(roster),
                                                     () => Random.value, out granted))
            {
                // 고를 수 없는 줄은 잠겨 있어 여기 올 일이 없다 — 오면 골드가 그 사이 바뀐 것이다.
                Debug.LogWarning($"[Event] 고를 수 없는 선택지 — {choice.label}", context);
                return;
            }

            if (removed != null) RunProgression.Current.RemoveSkill(removed);
            PlayLog.EventPicked(choice.label);

            string summary = choice.fight ? $"이기면 {RunEventRules.Summary(in choice)}" : RunEventRules.Summary(in choice);
            if (removed != null) summary += $"\n{removed} 스킬이 사라졌다.";
            if (granted != null) summary += $"\n{granted.skillName} 스킬을 얻었다.";

            string story = string.IsNullOrWhiteSpace(choice.outcome) ? "" : choice.outcome + "\n";
            eventResult = new[] { story + UiText.Kw(summary) };

            if (choice.fight) pendingFight = choice;
            else PartyBodies.Restore();   // 선택지가 기록의 체력을 바꿨다 — 몸에도 보이게

            Debug.Log($"[Event] 선택 — {choice.label} · {summary} (골드 {RunProgression.Current.Gold})", context);
            DialogueWindow.Open(speaker, eventResult, null, face);
        }
    }
}
