using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 프로젝트에 있는 모든 <see cref="PartyLoadout"/> · <see cref="PartyMemberData"/> 에셋을 훑는다.
    ///
    /// 이 검사가 없으면 저작 실수가 <b>플레이 도중에만</b> 드러난다 —
    /// 직업이 어긋난 카드는 조용히 덱에 들어가 영영 안 나가고 손패 자리만 차지한다.
    /// </summary>
    public class PartyLoadoutTests
    {
        private static T[] All<T>() where T : ScriptableObject
        {
            string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
            var list = new T[guids.Length];

            for (int i = 0; i < guids.Length; i++)
                list[i] = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));

            return list;
        }

        [Test]
        public void EveryMember_IsAuthoredConsistently()
        {
            foreach (PartyMemberData m in All<PartyMemberData>())
            {
                if (m == null) continue;

                Assert.That(PartyAssembleRules.IsValid(m, out string reason), Is.True,
                    $"{AssetDatabase.GetAssetPath(m)} — {reason}");
            }
        }

        [Test]
        public void EveryMember_FitsEquipSlotLimit()
        {
            foreach (PartyMemberData m in All<PartyMemberData>())
            {
                if (m == null) continue;

                Assert.That(m.equipped.Count, Is.LessThanOrEqualTo(Ally.EquipSlots),
                    $"{AssetDatabase.GetAssetPath(m)} 의 장착이 {m.equipped.Count}장이다 " +
                    $"(최대 {Ally.EquipSlots}장).");
            }
        }

        /// <summary>
        /// 동료는 장착 목록의 <b>사본</b>을 받아야 한다.
        /// 목록을 공유하면 동료가 스킬을 뺄 때 에셋이 바뀌어 다음 런까지 따라간다.
        /// </summary>
        [Test]
        public void CopyEquipped_DoesNotShareTheAssetsList()
        {
            var m = ScriptableObject.CreateInstance<PartyMemberData>();
            var skill = ScriptableObject.CreateInstance<SkillData>();
            try
            {
                m.equipped.Add(skill);

                List<SkillData> copy = m.CopyEquipped();
                Assert.That(copy, Is.EqualTo(new[] { skill }));

                copy.Clear();
                Assert.That(m.equipped, Is.EqualTo(new[] { skill }), "사본을 비웠는데 표가 바뀌었다");
            }
            finally
            {
                Object.DestroyImmediate(m);
                Object.DestroyImmediate(skill);
            }
        }

        [Test]
        public void EveryLoadout_FitsSlotCount()
        {
            foreach (PartyLoadout l in All<PartyLoadout>())
            {
                if (l == null) continue;

                Assert.That(l.members, Is.Not.Null, $"{AssetDatabase.GetAssetPath(l)} 의 members 가 null 이다.");
                Assert.That(l.members.Length, Is.LessThanOrEqualTo(PartyLoadout.MaxMembers),
                    $"{AssetDatabase.GetAssetPath(l)} 의 칸이 {PartyLoadout.MaxMembers}개를 넘는다 — " +
                    "넘친 동료는 조용히 잘린다.");
            }
        }
    }
}
