using System.Collections.Generic;
using NUnit.Framework;

namespace Prototype.Tests
{
    /// <summary>카탈로그가 새 스킬 20종만 담는지. 옛 에셋이 폴더에 남아 있어 섞이기 쉽다.</summary>
    public class SkillCatalogTests
    {
        [Test]
        public void Catalog_HoldsOnlyTheTwentyNewSkills()
        {
            var names = new HashSet<string>();
            var perRole = new Dictionary<Role, int>();
            foreach (SkillData s in SkillCatalog.Get().Skills)
            {
                Assert.That(s, Is.Not.Null, "카탈로그에 끊긴 참조가 있다");
                Assert.That(s.phase, Is.Not.EqualTo(SkillPhase.None), $"{s.name}: 옛 스킬이 섞였다");
                Assert.That(names.Add(s.skillName), Is.True, $"{s.skillName}: 이름이 겹치면 보유 스킬이 섞인다");
                perRole.TryGetValue(s.role, out int n);
                perRole[s.role] = n + 1;
            }

            Assert.That(perRole[Role.Tanker], Is.EqualTo(4));
            Assert.That(perRole[Role.Warrior], Is.EqualTo(4));
            Assert.That(perRole[Role.Archer], Is.EqualTo(4));
            Assert.That(perRole[Role.Wizard], Is.EqualTo(8));
        }
    }
}
