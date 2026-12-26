using NUnit.Framework;

namespace Prototype.Tests
{
    public class SkillContextTests
    {
        /// <summary>구조체 기본값 0이 그대로 새어 나가면 모든 스킬의 데미지가 0이 된다.</summary>
        [Test]
        public void SkillContext_DefaultDamageScale_IsOne()
        {
            Assert.That(default(SkillContext).DamageScale, Is.EqualTo(1f));
            Assert.That(new SkillContext { damageScale = 1.5f }.DamageScale, Is.EqualTo(1.5f));
        }
    }
}
