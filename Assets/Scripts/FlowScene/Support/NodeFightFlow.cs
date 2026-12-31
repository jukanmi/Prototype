using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Prototype
{
    /// <summary>이벤트 싸움 흐름 — NPC를 적으로 세우고 승패 · 보상 · 패배 화면을 처리한다.</summary>
    internal sealed class NodeFightFlow
    {
        private Enemy foe;
        private RunEventChoice reward;

        public bool IsFighting { get; private set; }
        public bool IsDefeated { get; private set; }

        /// <summary>NPC가 적으로 돌아선다. 이길 때까지 출구가 닫힌다.</summary>
        public void Start(GameObject owner, GameObject npc, EnemyData enemy,
                          float holdSeconds, bool elite, RunEventChoice choice, StageResultScreen resultUI)
        {
            if (npc == null || enemy == null)
            {
                Debug.LogError($"[Node] {owner.name}: 싸울 NPC · 적이 안 꽂혀 있다 — 싸움 없이 넘어간다.", owner);
                return;
            }

            Vector3 at = npc.transform.position;
            npc.SetActive(false);

            var spawner = owner.GetComponent<EnemySpawnService>();
            if (spawner == null) spawner = owner.AddComponent<EnemySpawnService>();

            foe = spawner.SpawnAt(enemy, at, holdSeconds, elite);
            if (foe == null) return;

            reward = choice;
            IsFighting = true;
            AudioManager.Instance?.PlayBattleBgm();   // 전투 칸처럼 지도까지 이어진다
            BattleStartEffects.Fire();
            resultUI?.HideExitArrow();

            Debug.Log($"[Node] 싸움 시작 — {enemy.name}", owner);
        }

        public void Tick(PartyRoster party, IReadOnlyList<PartyMemberData> roster, StageResultScreen resultUI,
                         Action onRetry, Action onLobby, Object context)
        {
            if (PartyBodies.Wiped(party)) Lose(resultUI, onRetry, onLobby);
            else if (foe == null || foe.Combat.IsDead) Win(roster, resultUI, context);
        }

        private void Win(IReadOnlyList<PartyMemberData> roster, StageResultScreen resultUI, Object context)
        {
            IsFighting = false;

            // 시간이 멈춘 채로 끝나면 출구까지 못 걷는다(BattleSceneController.HandleVictory와 같다).
            TimeControl.Reset();

            PartyBodies.Capture();
            RunEventRules.Apply(in reward, RunProgression.Current, roster, NodeWindows.AvailableSkills(roster),
                                () => Random.value, out SkillData granted);
            PartyBodies.Restore();

            // 지울 스킬이 없으면 안 열리고, 취소하면 삭제 없이 끝난다.
            if (reward.removeSkill)
                SkillRemoveWindow.Open(skill =>
                {
                    if (RunProgression.Current.RemoveSkill(skill)) Debug.Log($"[Node] 싸움 보상 스킬 삭제 — {skill}", context);
                });

            string skillName = granted != null ? $" · {granted.skillName}" : "";
            resultUI?.ShowExitArrow($"{RunEventRules.Summary(in reward)}{skillName} · 지도로", "승리");

            Debug.Log($"[Node] 싸움 승리 — {RunEventRules.Summary(in reward)} (골드 {RunProgression.Current.Gold})", context);
        }

        private void Lose(StageResultScreen resultUI, Action onRetry, Action onLobby)
        {
            IsFighting = false;
            IsDefeated = true;

            CastDirector.RecallScene();
            TimeControl.Reset();
            if (foe != null) foe.StopAI();

            resultUI?.HideExitArrow();
            resultUI?.ShowDefeat(onRetry, onLobby);

            PlayLog.NodeResult(PlayNode.Defeated);
            Debug.Log("[Node] 싸움 패배");
        }
    }
}
