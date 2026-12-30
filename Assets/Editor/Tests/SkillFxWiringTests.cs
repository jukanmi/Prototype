using NUnit.Framework;
using UnityEditor;

namespace Prototype.Tests
{
    /// <summary>
    /// 스킬 전용 연출(<see cref="SkillFxKind"/>) 배선.
    ///
    /// 연출은 타격 시각에 붙어 돌기 때문에 에셋의 타 수가 연출 구조와 맞아야 한다 —
    /// 돌진의 일섬 연출은 돌진 한 타 + 참격들이다. 타 수를 바꾸면 여기서 먼저 알린다.
    /// 셰이더도 Resources의 VfxLibrary가 잡고 있어야 빌드에 들어간다.
    /// </summary>
    public class SkillFxWiringTests
    {
        private const string SkillFolder = "Assets/Data/Skills/";

        private static SkillData Load(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<SkillData>(SkillFolder + name + ".asset");
            Assert.IsNotNull(s, $"{name} 에셋이 없다");
            return s;
        }

        [TestCase("SK_WR올려베기", SkillFxKind.UpwardSlash)]
        [TestCase("SK_WR돌진", SkillFxKind.FlashSlash)]
        [TestCase("SK_WR공중연참", SkillFxKind.ComboSlash)]
        [TestCase("SK_TK사슬견인", SkillFxKind.HookChain)]
        public void Skill_UsesItsFx(string name, SkillFxKind kind)
        {
            Assert.AreEqual(kind, Load(name).fx);
        }

        [Test]
        public void FlashSlash_HasDashAndSlashHits()
        {
            Assert.GreaterOrEqual(Load("SK_WR돌진").hitDataList.Count, 2, "1타 돌진 · 2타부터 참격");
        }

        [Test]
        public void VfxLibrary_HoldsSkillFxShaders()
        {
            VfxLibrary lib = AssetDatabase.LoadAssetAtPath<VfxLibrary>("Assets/Data/Resources/VfxLibrary.asset");
            Assert.IsNotNull(lib);
            Assert.IsNotNull(lib.animeSlash, "VFX/AnimeSlash");
            Assert.IsNotNull(lib.slashSpark, "VFX/SlashSpark");
            Assert.IsNotNull(lib.spinSlash, "VFX/SpinSlash");
            Assert.IsNotNull(lib.frostField, "VFX/FrostField");
            Assert.IsNotNull(lib.flashSlash, "VFX/FlashSlash");
            Assert.IsNotNull(lib.hookChain, "VFX/HookChain");
            Assert.IsNotNull(lib.chainBind, "VFX/ChainBind");
            Assert.IsNotNull(lib.magicMissile, "VFX/MagicMissile");
            Assert.IsNotNull(lib.manaRift, "VFX/ManaRift");
            Assert.IsNotNull(lib.manaSpear, "VFX/ManaSpear");
            Assert.IsNotNull(lib.shoulderCharge, "VFX/ShoulderCharge");
            Assert.IsNotNull(lib.spriteSilhouette, "VFX/SpriteSilhouette");
        }
    }
}
