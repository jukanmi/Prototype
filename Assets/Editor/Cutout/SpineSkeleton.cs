using System;
using System.Collections.Generic;

namespace Prototype.EditorTools
{
    /// <summary>
    /// Spine 3.8 JSON 중 컷아웃 규격(docs/Cutout_Character_Spec.md 1장)이 허용하는 부분만 담는다.
    /// 허용 밖의 기능이 들어 있으면 <see cref="Parse"/>가 예외를 던진다 — 조용히 무시하면
    /// 원본과 다르게 움직이는데 그 차이를 아무도 모른다.
    /// </summary>
    public sealed class SpineSkeleton
    {
        public float width;
        public float height;

        public readonly List<SpineBone> bones = new List<SpineBone>();
        public readonly List<SpineSlot> slots = new List<SpineSlot>();

        /// <summary>슬롯 이름 → (첨부 이름 → region). 스킨은 default 하나뿐이다.</summary>
        public readonly Dictionary<string, Dictionary<string, SpineRegion>> skin =
            new Dictionary<string, Dictionary<string, SpineRegion>>();

        public readonly Dictionary<string, SpineAnimation> animations = new Dictionary<string, SpineAnimation>();

        public SpineBone Bone(string name) => bones.Find(b => b.name == name);

        public SpineRegion Region(string slot, string attachment)
            => attachment != null && skin.TryGetValue(slot, out var map) && map.TryGetValue(attachment, out var r) ? r : null;

        // ── 읽기 ────────────────────────────────────────

        private static readonly string[] AllowedRoot = { "skeleton", "bones", "slots", "skins", "animations", "events" };
        private static readonly string[] AllowedBone = { "name", "parent", "x", "y", "rotation", "length", "scaleX", "scaleY", "color" };
        private static readonly string[] AllowedRegion = { "x", "y", "rotation", "scaleX", "scaleY", "width", "height", "path", "name" };
        private static readonly string[] AllowedAnimation = { "bones", "slots", "events", "drawOrder" };
        private static readonly string[] AllowedBoneTimeline = { "rotate", "translate", "scale" };
        private static readonly string[] AllowedSlotTimeline = { "attachment" };

        public static SpineSkeleton Parse(string json, string source)
        {
            object root = CutoutJson.Parse(json);
            var errors = new List<string>();
            var sk = new SpineSkeleton();

            CheckKeys(root, AllowedRoot, "최상위", errors);

            var header = CutoutJson.Obj(root, "skeleton");
            string version = CutoutJson.Str(header, "spine");
            if (version == null || !version.StartsWith("3.8"))
                errors.Add($"Spine 버전이 3.8이 아니다({version ?? "없음"})");
            sk.width = CutoutJson.Num(header, "width");
            sk.height = CutoutJson.Num(header, "height");

            foreach (object o in CutoutJson.Arr(root, "bones") ?? new List<object>())
            {
                CheckKeys(o, AllowedBone, "뼈 " + CutoutJson.Str(o, "name"), errors);
                sk.bones.Add(new SpineBone
                {
                    name = CutoutJson.Str(o, "name"),
                    parent = CutoutJson.Str(o, "parent"),
                    x = CutoutJson.Num(o, "x"),
                    y = CutoutJson.Num(o, "y"),
                    rotation = CutoutJson.Num(o, "rotation"),
                    scaleX = CutoutJson.Num(o, "scaleX", 1f),
                    scaleY = CutoutJson.Num(o, "scaleY", 1f),
                });
            }

            foreach (object o in CutoutJson.Arr(root, "slots") ?? new List<object>())
            {
                if (CutoutJson.Has(o, "blend") || CutoutJson.Has(o, "dark"))
                    errors.Add($"슬롯 {CutoutJson.Str(o, "name")}: blend · dark 색은 지원하지 않는다");
                sk.slots.Add(new SpineSlot
                {
                    name = CutoutJson.Str(o, "name"),
                    bone = CutoutJson.Str(o, "bone"),
                    attachment = CutoutJson.Str(o, "attachment"),
                });
            }

            ReadSkin(root, sk, errors);

            var anims = CutoutJson.Obj(root, "animations");
            if (anims != null)
                foreach (var pair in anims)
                    sk.animations[pair.Key] = ReadAnimation(pair.Key, pair.Value, errors);

            // 참조 무결성 — 없는 뼈 · 슬롯을 가리키는 키는 빌드 중 null로 터진다. 여기서 이름으로 알린다.
            foreach (SpineBone b in sk.bones)
                if (b.parent != null && sk.Bone(b.parent) == null) errors.Add($"뼈 {b.name}: 부모 {b.parent}가 없다");
            foreach (SpineSlot s in sk.slots)
                if (sk.Bone(s.bone) == null) errors.Add($"슬롯 {s.name}: 뼈 {s.bone}가 없다");
            foreach (SpineAnimation a in sk.animations.Values)
            {
                foreach (string b in a.bones.Keys)
                    if (sk.Bone(b) == null) errors.Add($"애니 {a.name}: 없는 뼈 {b}");
                foreach (var pair in a.attachments)
                {
                    if (sk.slots.Find(s => s.name == pair.Key) == null) errors.Add($"애니 {a.name}: 없는 슬롯 {pair.Key}");
                    foreach (SpineAttachmentKey k in pair.Value)
                        if (k.name != null && sk.Region(pair.Key, k.name) == null)
                            errors.Add($"애니 {a.name}: 슬롯 {pair.Key}에 첨부 {k.name}가 없다");
                }

                // 그리는 순서 — 없는 슬롯 · 범위 밖 오프셋은 굽는 중에 순서가 뒤엉킨다. 여기서 이름으로 알린다.
                List<string> slotNames = sk.slots.ConvertAll(s => s.name);
                foreach (SpineDrawOrderKey k in a.drawOrder)
                    if (CutoutRigMath.ResolveDrawOrder(k, slotNames) == null)
                        errors.Add($"애니 {a.name}: {k.time:0.##}초 그리는 순서가 슬롯 목록과 안 맞는다");
            }

            if (errors.Count > 0)
                throw new InvalidOperationException(
                    $"[Cutout] {source}: 컷아웃 규격 위반 {errors.Count}건\n - " + string.Join("\n - ", errors));

            return sk;
        }

        private static void ReadSkin(object root, SpineSkeleton sk, List<string> errors)
        {
            var skins = CutoutJson.Arr(root, "skins");
            if (skins == null || skins.Count == 0) { errors.Add("스킨이 없다"); return; }
            if (skins.Count > 1) errors.Add($"스킨이 {skins.Count}개다 — default 하나만 쓴다");

            object skin = skins[0];
            if (CutoutJson.Str(skin, "name") != "default") errors.Add("첫 스킨 이름이 default가 아니다");

            var slotsMap = CutoutJson.Obj(skin, "attachments");
            if (slotsMap == null) return;

            foreach (var slotPair in slotsMap)
            {
                var map = new Dictionary<string, SpineRegion>();
                sk.skin[slotPair.Key] = map;

                if (!(slotPair.Value is Dictionary<string, object> atts)) continue;
                foreach (var att in atts)
                {
                    string type = CutoutJson.Str(att.Value, "type");
                    if (type != null && type != "region")
                    {
                        errors.Add($"첨부 {slotPair.Key}/{att.Key}: {type} — region만 쓴다");
                        continue;
                    }
                    CheckKeys(att.Value, AllowedRegion, $"첨부 {slotPair.Key}/{att.Key}", errors);

                    map[att.Key] = new SpineRegion
                    {
                        name = att.Key,
                        path = CutoutJson.Str(att.Value, "path") ?? att.Key,
                        x = CutoutJson.Num(att.Value, "x"),
                        y = CutoutJson.Num(att.Value, "y"),
                        rotation = CutoutJson.Num(att.Value, "rotation"),
                        scaleX = CutoutJson.Num(att.Value, "scaleX", 1f),
                        scaleY = CutoutJson.Num(att.Value, "scaleY", 1f),
                        width = CutoutJson.Num(att.Value, "width"),
                        height = CutoutJson.Num(att.Value, "height"),
                    };
                }
            }
        }

        private static SpineAnimation ReadAnimation(string name, object o, List<string> errors)
        {
            var a = new SpineAnimation { name = name };
            CheckKeys(o, AllowedAnimation, "애니 " + name, errors);

            var bones = CutoutJson.Obj(o, "bones");
            if (bones != null)
                foreach (var pair in bones)
                {
                    CheckKeys(pair.Value, AllowedBoneTimeline, $"애니 {name} 뼈 {pair.Key}", errors);
                    var tl = new SpineBoneTimelines
                    {
                        rotate = ReadKeys(CutoutJson.Arr(pair.Value, "rotate"), "angle", null, 0f),
                        translate = ReadKeys(CutoutJson.Arr(pair.Value, "translate"), "x", "y", 0f),
                        scale = ReadKeys(CutoutJson.Arr(pair.Value, "scale"), "x", "y", 1f),
                    };
                    a.bones[pair.Key] = tl;
                }

            var slots = CutoutJson.Obj(o, "slots");
            if (slots != null)
                foreach (var pair in slots)
                {
                    CheckKeys(pair.Value, AllowedSlotTimeline, $"애니 {name} 슬롯 {pair.Key}", errors);
                    var keys = new List<SpineAttachmentKey>();
                    foreach (object k in CutoutJson.Arr(pair.Value, "attachment") ?? new List<object>())
                        keys.Add(new SpineAttachmentKey { time = CutoutJson.Num(k, "time"), name = CutoutJson.Str(k, "name") });
                    a.attachments[pair.Key] = keys;
                }

            foreach (object e in CutoutJson.Arr(o, "events") ?? new List<object>())
                a.events.Add(new SpineEventKey { time = CutoutJson.Num(e, "time"), name = CutoutJson.Str(e, "name") });

            foreach (object k in CutoutJson.Arr(o, "drawOrder") ?? new List<object>())
            {
                var key = new SpineDrawOrderKey { time = CutoutJson.Num(k, "time") };
                foreach (object off in CutoutJson.Arr(k, "offsets") ?? new List<object>())
                    key.offsets.Add(new KeyValuePair<string, int>(CutoutJson.Str(off, "slot"), (int)CutoutJson.Num(off, "offset")));
                a.drawOrder.Add(key);
            }

            a.duration = a.ComputeDuration();
            return a;
        }

        private static List<SpineKey> ReadKeys(List<object> raw, string first, string second, float fallback)
        {
            var keys = new List<SpineKey>();
            if (raw == null) return keys;

            foreach (object k in raw)
            {
                var key = new SpineKey
                {
                    time = CutoutJson.Num(k, "time"),
                    a = CutoutJson.Num(k, first, fallback),
                    b = second != null ? CutoutJson.Num(k, second, fallback) : 0f,
                };

                if (k is Dictionary<string, object> d && d.TryGetValue("curve", out object curve))
                {
                    if (curve is string s && s == "stepped") key.curve = SpineCurve.Stepped;
                    else if (curve is double cx1)
                    {
                        key.curve = SpineCurve.Bezier;
                        key.cx1 = (float)cx1;
                        key.cy1 = CutoutJson.Num(k, "c2");
                        key.cx2 = CutoutJson.Num(k, "c3", 1f);
                        key.cy2 = CutoutJson.Num(k, "c4", 1f);
                    }
                }

                keys.Add(key);
            }

            return keys;
        }

        private static void CheckKeys(object o, string[] allowed, string where, List<string> errors)
        {
            if (!(o is Dictionary<string, object> d)) return;
            foreach (string key in d.Keys)
                if (Array.IndexOf(allowed, key) < 0)
                    errors.Add($"{where}: '{key}'는 컷아웃 규격에 없는 기능이다");
        }
    }

    public sealed class SpineBone
    {
        public string name, parent;
        public float x, y, rotation, scaleX = 1f, scaleY = 1f;
    }

    public sealed class SpineSlot
    {
        public string name, bone, attachment;
    }

    public sealed class SpineRegion
    {
        public string name, path;
        public float x, y, rotation, scaleX = 1f, scaleY = 1f, width, height;
    }

    public enum SpineCurve { Linear, Stepped, Bezier }

    /// <summary>
    /// 키 하나. 회전이면 <see cref="a"/>만, 이동 · 배율이면 <see cref="a"/>·<see cref="b"/>(x · y)를 쓴다.
    /// 곡선은 <b>이 키에서 다음 키로 가는</b> 보간이다(Spine 규칙).
    /// </summary>
    public struct SpineKey
    {
        public float time, a, b;
        public SpineCurve curve;
        public float cx1, cy1, cx2, cy2;
    }

    public struct SpineAttachmentKey
    {
        public float time;
        /// <summary>null이면 그 시각부터 숨긴다.</summary>
        public string name;
    }

    public struct SpineEventKey
    {
        public float time;
        public string name;
    }

    /// <summary>
    /// 그리는 순서 키 하나 — 슬롯을 셋업 자리에서 몇 칸 옮기는가(Spine 규칙). 오프셋이 비면 셋업 순서로 돌아간다.
    /// 다음 키까지 그대로다(보간 없음).
    /// </summary>
    public sealed class SpineDrawOrderKey
    {
        public float time;
        public readonly List<KeyValuePair<string, int>> offsets = new List<KeyValuePair<string, int>>();
    }

    public sealed class SpineBoneTimelines
    {
        public List<SpineKey> rotate = new List<SpineKey>();
        public List<SpineKey> translate = new List<SpineKey>();
        public List<SpineKey> scale = new List<SpineKey>();
    }

    public sealed class SpineAnimation
    {
        public string name;
        public float duration;
        public readonly Dictionary<string, SpineBoneTimelines> bones = new Dictionary<string, SpineBoneTimelines>();
        public readonly Dictionary<string, List<SpineAttachmentKey>> attachments = new Dictionary<string, List<SpineAttachmentKey>>();
        public readonly List<SpineEventKey> events = new List<SpineEventKey>();
        public readonly List<SpineDrawOrderKey> drawOrder = new List<SpineDrawOrderKey>();

        /// <summary>이 이름의 이벤트 시각. 없으면 -1.</summary>
        public float EventTime(string eventName)
        {
            foreach (SpineEventKey e in events)
                if (e.name == eventName) return e.time;
            return -1f;
        }

        internal float ComputeDuration()
        {
            float d = 0f;
            foreach (SpineBoneTimelines tl in bones.Values)
            {
                foreach (SpineKey k in tl.rotate) d = Math.Max(d, k.time);
                foreach (SpineKey k in tl.translate) d = Math.Max(d, k.time);
                foreach (SpineKey k in tl.scale) d = Math.Max(d, k.time);
            }
            foreach (var keys in attachments.Values)
                foreach (SpineAttachmentKey k in keys) d = Math.Max(d, k.time);
            foreach (SpineEventKey e in events) d = Math.Max(d, e.time);
            foreach (SpineDrawOrderKey k in drawOrder) d = Math.Max(d, k.time);
            return d;
        }
    }
}
