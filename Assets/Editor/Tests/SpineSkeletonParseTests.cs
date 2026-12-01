using System;
using NUnit.Framework;
using Prototype.EditorTools;

namespace Prototype.Tests
{
    /// <summary>
    /// 컷아웃 규격(docs/Cutout_Character_Spec.md 1.1)의 입구. 허용 밖 기능은 <b>에러로 멈춰야</b> 한다 —
    /// 조용히 무시하면 원본과 다르게 움직이는데 아무도 모른다.
    /// </summary>
    public class SpineSkeletonParseTests
    {
        private const string Minimal = @"{
  ""skeleton"": { ""spine"": ""3.8.99"", ""width"": 100, ""height"": 200 },
  ""bones"": [ { ""name"": ""root"" }, { ""name"": ""hip"", ""parent"": ""root"", ""x"": 1, ""y"": 2, ""rotation"": 90 } ],
  ""slots"": [ { ""name"": ""Body"", ""bone"": ""hip"", ""attachment"": ""Body"" } ],
  ""skins"": [ { ""name"": ""default"", ""attachments"": { ""Body"": { ""Body"": { ""x"": 3, ""y"": 4, ""rotation"": -90, ""width"": 10, ""height"": 20 } } } } ],
  ""events"": { ""hit"": {} },
  ""animations"": {
    ""attack"": {
      ""bones"": { ""hip"": { ""rotate"": [ { ""time"": 0, ""angle"": 0, ""curve"": 0.25, ""c2"": 0, ""c3"": 0.75, ""c4"": 1 }, { ""time"": 1.0, ""angle"": 10 } ] } },
      ""events"": [ { ""time"": 0.56, ""name"": ""hit"" } ]
    }
  }
}";

        [Test]
        public void Parse_ReadsBonesSlotsSkinAndAnimation()
        {
            SpineSkeleton sk = SpineSkeleton.Parse(Minimal, "test");

            Assert.That(sk.height, Is.EqualTo(200f));
            Assert.That(sk.bones.Count, Is.EqualTo(2));
            Assert.That(sk.Bone("hip").rotation, Is.EqualTo(90f));
            Assert.That(sk.Region("Body", "Body").width, Is.EqualTo(10f));

            SpineAnimation attack = sk.animations["attack"];
            Assert.That(attack.duration, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(attack.EventTime("hit"), Is.EqualTo(0.56f).Within(1e-5f));
            Assert.That(attack.bones["hip"].rotate[0].curve, Is.EqualTo(SpineCurve.Bezier));
        }

        [Test]
        public void Parse_RejectsMesh()
        {
            string json = Minimal.Replace(@"""Body"": { ""x"": 3", @"""Body"": { ""type"": ""mesh"", ""x"": 3");
            Assert.Throws<InvalidOperationException>(() => SpineSkeleton.Parse(json, "test"));
        }

        [Test]
        public void Parse_RejectsIk()
        {
            string json = Minimal.Replace(@"""events"": { ""hit"": {} },", @"""events"": { ""hit"": {} }, ""ik"": [],");
            Assert.Throws<InvalidOperationException>(() => SpineSkeleton.Parse(json, "test"));
        }

        /// <summary>그리는 순서 타임라인은 읽는다(사냥개의 다운 · 기상) — 슬롯 순서를 굽는 클립이 받는다.</summary>
        [Test]
        public void Parse_ReadsDrawOrderTimeline()
        {
            string json = Minimal.Replace(@"""attack"": {",
                @"""attack"": { ""drawOrder"": [ { ""time"": 0.3, ""offsets"": [ { ""slot"": ""Body"", ""offset"": 0 } ] }, { ""time"": 0.6 } ],");
            SpineAnimation attack = SpineSkeleton.Parse(json, "test").animations["attack"];

            Assert.That(attack.drawOrder.Count, Is.EqualTo(2));
            Assert.That(attack.drawOrder[0].offsets[0].Key, Is.EqualTo("Body"));
            Assert.That(attack.drawOrder[1].offsets, Is.Empty, "오프셋 없는 키는 셋업 순서로 돌아간다");
        }

        [Test]
        public void Parse_RejectsDrawOrderToUnknownSlot()
        {
            string json = Minimal.Replace(@"""attack"": {",
                @"""attack"": { ""drawOrder"": [ { ""time"": 0, ""offsets"": [ { ""slot"": ""Nope"", ""offset"": 1 } ] } ],");
            Assert.Throws<InvalidOperationException>(() => SpineSkeleton.Parse(json, "test"));
        }

        [Test]
        public void Parse_RejectsWrongVersion()
        {
            string json = Minimal.Replace("3.8.99", "4.1.00");
            Assert.Throws<InvalidOperationException>(() => SpineSkeleton.Parse(json, "test"));
        }

        [Test]
        public void Parse_RejectsMissingAttachmentReference()
        {
            string json = Minimal.Replace(@"""events"": [ { ""time"": 0.56, ""name"": ""hit"" } ]",
                @"""events"": [ { ""time"": 0.56, ""name"": ""hit"" } ], ""slots"": { ""Body"": { ""attachment"": [ { ""time"": 0, ""name"": ""Nope"" } ] } }");
            Assert.Throws<InvalidOperationException>(() => SpineSkeleton.Parse(json, "test"));
        }

        [Test]
        public void Json_ParsesNullAndEscapes()
        {
            object o = CutoutJson.Parse(@"{ ""a"": null, ""b"": ""x\""y"", ""c"": [1, -2.5e1] }");
            Assert.That(CutoutJson.Str(o, "a"), Is.Null);
            Assert.That(CutoutJson.Str(o, "b"), Is.EqualTo("x\"y"));
            Assert.That(CutoutJson.Arr(o, "c")[1], Is.EqualTo(-25.0));
        }
    }
}
