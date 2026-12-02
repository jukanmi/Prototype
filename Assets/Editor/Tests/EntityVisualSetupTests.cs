using NUnit.Framework;
using Prototype.EditorTools;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 몸 스프라이트의 공통 시각 설정. 그림은 캐릭터마다 달라도(플레이어 낱장 · 동료 시트 · 컷아웃 리그) 규칙은 같다 —
    /// spriteOffsetY가 0이 아니면 발이 바닥에서 뜨고,
    /// flipToFacing이 꺼져 있으면 왼쪽으로 걸어도 오른쪽을 본다 — 그림은 한 방향으로만 그린다.
    /// </summary>
    public class EntityVisualSetupTests
    {
        private static readonly string[] PrefabPaths =
        {
            // 경로가 아니라 컴포넌트로 찾는다 — 프리팹을 옮겨도 안 끊긴다.
            PrefabLocator.PlayerPath,
            PrefabLocator.AllyPath,
            "Assets/Prefabs/Enemy/enemy.prefab",
            "Assets/Prefabs/Enemy/Enemy_GoblinDagger.prefab",
            "Assets/Prefabs/Enemy/Enemy_Hound.prefab",
            "Assets/Prefabs/Enemy/Enemy_GoblinBomber.prefab",
        };

        private static SpriteRenderer BodyOf(GameObject root)
        {
            Transform sprite = root.transform.Find("View/Sprite");
            Assert.That(sprite, Is.Not.Null, $"{root.name}: View/Sprite가 없다");
            var sr = sprite.GetComponent<SpriteRenderer>();
            Assert.That(sr, Is.Not.Null, $"{root.name}: View/Sprite에 SpriteRenderer가 없다");
            return sr;
        }

        [TestCaseSource(nameof(PrefabPaths))]
        public void EveryEntity_StandsOnFeet_AndFlipsToFacing(string prefabPath)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.That(root, Is.Not.Null, $"프리팹이 없다: {prefabPath}");

            SpriteRenderer body = BodyOf(root);

            var view = root.GetComponent<BeltScrollView>();
            Assert.That(view, Is.Not.Null, $"{root.name}: BeltScrollView가 없다");

            var so = new SerializedObject(view);
            Assert.That(so.FindProperty("spriteOffsetY").floatValue, Is.EqualTo(0f).Within(0.0001f),
                $"{root.name}: spriteOffsetY가 0이 아니라 발이 뜬다");
            Assert.That(so.FindProperty("flipToFacing").boolValue, Is.True,
                $"{root.name}: flipToFacing이 꺼져 있다");
            Assert.That(so.FindProperty("facingRenderer").objectReferenceValue, Is.SameAs(body),
                $"{root.name}: facingRenderer가 몸 렌더러를 안 가리킨다");
        }
    }
}
