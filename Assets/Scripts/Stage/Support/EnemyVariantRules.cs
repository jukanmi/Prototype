namespace Prototype
{
    /// <summary>
    /// 웨이브 자리 하나에 원본과 변형 중 무엇을 세울지. 순수 함수라 테스트가 주사위 값을 넣어 부른다.
    ///
    /// 웨이브 애셋은 "전사 자리 · 마법사 자리"만 적는다(<see cref="EnemyRole"/>). 변형 적(단도 고블린 ·
    /// 폭탄 고블린)을 역할로 늘리지 않고 <b>소환하는 순간 자리를 바꿔 끼우는</b> 이유는 둘이다 —
    /// 역할 정수가 애셋에 박혀 있어 늘리면 깨지기 쉽고, 웨이브를 하나도 안 고쳐도 모든 전투에 섞여 나온다.
    /// </summary>
    public static class EnemyVariantRules
    {
        /// <param name="original">역할의 원본 데이터.</param>
        /// <param name="variant">그 자리의 변형. 없거나 프리팹이 없으면 언제나 원본이다.</param>
        /// <param name="chance">변형이 나올 확률(0~1).</param>
        /// <param name="roll">[0, 1) 주사위 값. 이 값이 확률보다 작으면 변형이다.</param>
        public static EnemyData Pick(EnemyData original, EnemyData variant, float chance, float roll)
        {
            // 원본이 빠진 씬은 배선 사고다. 변형으로 메우면 그 사고가 화면에서 안 보이게 된다.
            if (original == null) return null;
            if (variant == null || variant.prefab == null) return original;

            return roll < chance ? variant : original;
        }
    }
}
