using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Prototype.EditorTools
{
    /// <summary>Animator 상태 하나를 Spine 애니메이션의 어느 구간으로 굽는지.</summary>
    public sealed class CutoutClipSpec
    {
        /// <summary>Animator 상태 이름. 클립 이름은 <c>{접두}_{상태}</c>다.</summary>
        public string state;
        /// <summary>Spine 애니메이션 이름.</summary>
        public string anim;
        /// <summary>구간 시작(초).</summary>
        public float from;
        /// <summary>구간 끝(초). 음수면 애니메이션 끝까지.</summary>
        public float to = -1f;
        public bool loop;

        public CutoutClipSpec(string state, string anim, bool loop = false, float from = 0f, float to = -1f)
        {
            this.state = state;
            this.anim = anim;
            this.loop = loop;
            this.from = from;
            this.to = to;
        }
    }

    /// <summary>프리팹 안에 지은 리그. 클립 경로를 계산할 때 쓴다.</summary>
    public sealed class CutoutRig
    {
        public Transform rig;
        public readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        public readonly Dictionary<string, Transform> slots = new Dictionary<string, Transform>();
        public readonly Dictionary<string, SpriteRenderer> renderers = new Dictionary<string, SpriteRenderer>();
    }

    /// <summary>
    /// 컷아웃 캐릭터(docs/Cutout_Character_Spec.md)의 공통 파이프라인 — 임포트 → 리그 → 클립 → 컨트롤러.
    /// 캐릭터별 설정과 프리팹 · 데이터 연결은 부르는 쪽(캐릭터별 빌더 — 고블린 · 사냥개용은 다 굽고 지웠다)이 한다.
    ///
    /// 여러 번 돌려도 같은 결과가 나온다. 클립 · 컨트롤러 애셋은 지우지 않고 덮어써 GUID가 유지된다.
    /// </summary>
    public static class CutoutRigBuilder
    {
        public const int SampleRate = 60;
        public const string SpritePath = "View/Sprite";

        // ── 임포트 ──────────────────────────────────────

        /// <summary>부위 PNG를 낱장 스프라이트로 굳힌다. 피벗 가운데 · 캐릭터 PPU · 밉맵 끔.</summary>
        public static void ImportSprites(string imageFolder, float ppu)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { imageFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);

                importer.spritePivot = new Vector2(0.5f, 0.5f);
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
        }

        public static Sprite LoadSprite(string imageFolder, SpineRegion region)
        {
            if (region == null) return null;
            string path = $"{imageFolder}/{region.path}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException($"[Cutout] 스프라이트를 못 읽었다: {path}");
            return sprite;
        }

        // ── 리그 ────────────────────────────────────────

        /// <summary>
        /// <c>View/Sprite</c> 아래에 리그를 새로 짓는다. 예전 리그는 지운다.
        ///
        /// 계층(규격 3.1): <c>{name}Rig</c>(SortingGroup · 좌우 반전은 LayeredCharacterVisual 몫)
        /// → <c>Orient</c>(원본 방향 보정, 상수) → Spine 뼈들 → 부위.
        /// 원본 방향을 <c>{name}Rig</c>에 넣지 않는 이유: LayeredCharacterVisual이 그 배율을 Abs로 덮어쓴다.
        /// </summary>
        public static CutoutRig BuildRig(GameObject root, SpineSkeleton sk, string name,
                                         string imageFolder, float ppu, bool artFacesLeft)
        {
            Transform spriteRoot = root.transform.Find(SpritePath);
            if (spriteRoot == null) throw new InvalidOperationException($"[Cutout] {root.name}: {SpritePath}가 없다");

            var proxy = spriteRoot.GetComponent<SpriteRenderer>();
            if (proxy == null) throw new InvalidOperationException($"[Cutout] {root.name}: {SpritePath}에 SpriteRenderer가 없다");

            // 예전 리그 · 연결을 걷어낸다. 다시 돌려도 같은 결과가 나와야 한다.
            Transform old = spriteRoot.Find(name + "Rig");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var oldVisual = spriteRoot.GetComponent<LayeredCharacterVisual>();
            if (oldVisual != null) UnityEngine.Object.DestroyImmediate(oldVisual);

            // 대리 렌더러의 색이 부위로 복사된다. 원본 적의 몸 틴트(전사는 붉은색)가 남으면 고블린이 물든다.
            proxy.color = Color.white;
            proxy.forceRenderingOff = false;
            spriteRoot.localPosition = Vector3.zero;
            spriteRoot.localRotation = Quaternion.identity;
            spriteRoot.localScale = Vector3.one;

            var result = new CutoutRig();
            result.rig = Node(name + "Rig", spriteRoot);
            var group = result.rig.gameObject.AddComponent<SortingGroup>();

            Transform orient = Node("Orient", result.rig);
            orient.localScale = new Vector3(artFacesLeft ? -1f : 1f, 1f, 1f);

            // Spine은 부모 뼈가 자식보다 먼저 나온다.
            foreach (SpineBone b in sk.bones)
            {
                Transform parent = b.parent == null ? orient : result.bones[b.parent];
                Transform node = Node(b.name, parent);
                ApplyBone(node, b, ppu);
                result.bones[b.name] = node;
            }

            var parts = new List<SpriteRenderer>();
            for (int i = 0; i < sk.slots.Count; i++)
            {
                SpineSlot slot = sk.slots[i];
                Transform node = Node(slot.name, result.bones[slot.bone]);
                var renderer = node.gameObject.AddComponent<SpriteRenderer>();
                renderer.sharedMaterial = proxy.sharedMaterial;
                renderer.sortingOrder = i;   // 슬롯 순서 = 그리는 순서(0이 맨 뒤)

                SpineRegion region = sk.Region(slot.name, slot.attachment);
                ApplyRegion(node, region, ppu);
                renderer.sprite = LoadSprite(imageFolder, region);   // 셋업에서 비어 있으면 null — 안 그린다

                result.slots[slot.name] = node;
                result.renderers[slot.name] = renderer;
                parts.Add(renderer);
            }

            var visual = spriteRoot.gameObject.AddComponent<LayeredCharacterVisual>();
            var so = new SerializedObject(visual);
            so.FindProperty("source").objectReferenceValue = proxy;
            so.FindProperty("rig").objectReferenceValue = result.rig;
            so.FindProperty("sortingGroup").objectReferenceValue = group;
            SerializedProperty list = so.FindProperty("parts");
            list.arraySize = parts.Count;
            for (int i = 0; i < parts.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = parts[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            visual.Sync();

            return result;
        }

        private static void ApplyBone(Transform node, SpineBone b, float ppu)
        {
            node.localPosition = new Vector3(b.x / ppu, b.y / ppu, 0f);
            node.localRotation = Quaternion.Euler(0f, 0f, b.rotation);
            node.localScale = new Vector3(b.scaleX, b.scaleY, 1f);
        }

        private static void ApplyRegion(Transform node, SpineRegion r, float ppu)
        {
            if (r == null) return;
            node.localPosition = new Vector3(r.x / ppu, r.y / ppu, 0f);
            node.localRotation = Quaternion.Euler(0f, 0f, r.rotation);
            node.localScale = new Vector3(r.scaleX, r.scaleY, 1f);
        }

        private static Transform Node(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // ── 클립 ────────────────────────────────────────

        /// <summary>
        /// 상태마다 클립을 굽는다. 돌려주는 사전의 키는 Animator 상태 이름이다.
        ///
        /// <b>모든 클립에 모든 커브를 쓴다</b>(규격 3.4). 상태는 writeDefaultValues가 꺼져 있어,
        /// 어떤 클립이 안 건드린 값은 직전 클립 값으로 남는다 — 공격에서 바뀐 입이 걷기에서도 남는 식이다.
        /// </summary>
        public static Dictionary<string, AnimationClip> BakeClips(
            CutoutRig rig, Transform root, SpineSkeleton sk, string outputFolder, string prefix,
            IEnumerable<CutoutClipSpec> specs, string imageFolder, float ppu)
        {
            EnsureFolder(outputFolder);
            var clips = new Dictionary<string, AnimationClip>();

            foreach (CutoutClipSpec spec in specs)
            {
                if (!sk.animations.TryGetValue(spec.anim, out SpineAnimation anim))
                    throw new InvalidOperationException($"[Cutout] {prefix}: Spine 애니메이션 '{spec.anim}'이 없다 ({spec.state})");

                string clipName = spec.state == "Skill" ? EntityAnimator.SkillSlotClip : $"{prefix}_{spec.state}";
                clips[spec.state] = Bake(rig, root, sk, anim, spec, $"{outputFolder}/{clipName}.anim", clipName, imageFolder, ppu);
            }

            return clips;
        }

        private static AnimationClip Bake(CutoutRig rig, Transform root, SpineSkeleton sk, SpineAnimation anim,
                                          CutoutClipSpec spec, string path, string clipName,
                                          string imageFolder, float ppu)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();
            clip.name = clipName;
            clip.frameRate = SampleRate;

            float t0 = Mathf.Max(0f, spec.from);
            float t1 = spec.to >= 0f ? spec.to : anim.duration;
            float length = Mathf.Max(1f / SampleRate, t1 - t0);
            int steps = Mathf.Max(1, Mathf.CeilToInt(length * SampleRate));

            var times = new float[steps + 1];
            for (int i = 0; i <= steps; i++) times[i] = i * length / steps;

            // 뼈
            foreach (SpineBone b in sk.bones)
            {
                anim.bones.TryGetValue(b.name, out SpineBoneTimelines tl);
                var px = new float[times.Length];
                var py = new float[times.Length];
                var rz = new float[times.Length];
                var sx = new float[times.Length];
                var sy = new float[times.Length];

                for (int i = 0; i < times.Length; i++)
                {
                    float t = t0 + times[i];
                    Vector2 move = CutoutRigMath.PairAt(tl?.translate, t, Vector2.zero);
                    Vector2 scale = CutoutRigMath.PairAt(tl?.scale, t, Vector2.one);
                    float rot = b.rotation + CutoutRigMath.RotateAt(tl?.rotate, t);

                    px[i] = (b.x + move.x) / ppu;
                    py[i] = (b.y + move.y) / ppu;
                    rz[i] = i == 0 ? rot : CutoutRigMath.Unwrap(rz[i - 1], rot);
                    sx[i] = b.scaleX * scale.x;
                    sy[i] = b.scaleY * scale.y;
                }

                string bonePath = AnimationUtility.CalculateTransformPath(rig.bones[b.name], root);
                SetCurve(clip, bonePath, typeof(Transform), "m_LocalPosition.x", times, px);
                SetCurve(clip, bonePath, typeof(Transform), "m_LocalPosition.y", times, py);
                SetCurve(clip, bonePath, typeof(Transform), "localEulerAnglesRaw.z", times, rz);
                SetCurve(clip, bonePath, typeof(Transform), "m_LocalScale.x", times, sx);
                SetCurve(clip, bonePath, typeof(Transform), "m_LocalScale.y", times, sy);
            }

            List<string> slotNames = sk.slots.ConvertAll(s => s.name);

            // 슬롯 — 첨부가 바뀌면 그림과 함께 그 첨부의 자리 · 각도도 바뀐다(입 두 장은 위치가 다르다).
            //
            // 숨김은 <b>스프라이트를 비워서</b> 한다. m_Enabled를 굽지 않는 이유: LayeredCharacterVisual이
            // 매 LateUpdate에 부위의 enabled를 대리 렌더러 값으로 덮어써(사망 · 숨김 동기화) 클립 값이 지워진다.
            foreach (SpineSlot slot in sk.slots)
            {
                anim.attachments.TryGetValue(slot.name, out List<SpineAttachmentKey> keys);

                var px = new float[times.Length];
                var py = new float[times.Length];
                var rz = new float[times.Length];
                var sx = new float[times.Length];
                var sy = new float[times.Length];
                var drawAt = new float[times.Length];
                int slotIndex = slotNames.IndexOf(slot.name);
                var sprites = new List<ObjectReferenceKeyframe>();
                string lastName = null;
                SpineRegion held = sk.Region(slot.name, slot.attachment);

                for (int i = 0; i < times.Length; i++)
                {
                    string att = CutoutRigMath.AttachmentAt(keys, t0 + times[i], slot.attachment);
                    SpineRegion region = sk.Region(slot.name, att);
                    if (region != null) held = region;   // 숨김 동안엔 마지막 자리를 유지한다

                    px[i] = held != null ? held.x / ppu : 0f;
                    py[i] = held != null ? held.y / ppu : 0f;
                    rz[i] = held != null ? held.rotation : 0f;
                    sx[i] = held != null ? held.scaleX : 1f;
                    sy[i] = held != null ? held.scaleY : 1f;
                    drawAt[i] = CutoutRigMath.DrawPosition(anim.drawOrder, t0 + times[i], slotNames, slotIndex);

                    string shown = region != null ? region.name : null;
                    if (sprites.Count == 0 || shown != lastName)
                    {
                        // 숨김이면 null 스프라이트 — 아무것도 안 그린다.
                        sprites.Add(new ObjectReferenceKeyframe { time = times[i], value = LoadSprite(imageFolder, region) });
                        lastName = shown;
                    }
                }

                string slotPath = AnimationUtility.CalculateTransformPath(rig.slots[slot.name], root);
                SetCurve(clip, slotPath, typeof(Transform), "m_LocalPosition.x", times, px, stepped: true);
                SetCurve(clip, slotPath, typeof(Transform), "m_LocalPosition.y", times, py, stepped: true);
                SetCurve(clip, slotPath, typeof(Transform), "localEulerAnglesRaw.z", times, rz, stepped: true);
                SetCurve(clip, slotPath, typeof(Transform), "m_LocalScale.x", times, sx, stepped: true);
                SetCurve(clip, slotPath, typeof(Transform), "m_LocalScale.y", times, sy, stepped: true);

                // 그리는 순서도 모든 클립이 쓴다 — 안 쓰면 다운에서 바뀐 순서가 다음 클립까지 남는다. 리그 셋업 값은 슬롯 번호다.
                SetCurve(clip, slotPath, typeof(SpriteRenderer), "m_SortingOrder", times, drawAt, stepped: true);

                // 끝 시각에도 키를 둔다. 길이 계산(clip.length)이 PPtr 커브에도 걸린다.
                sprites.Add(new ObjectReferenceKeyframe { time = length, value = sprites[sprites.Count - 1].value });
                AnimationUtility.SetObjectReferenceCurve(clip,
                    EditorCurveBinding.PPtrCurve(slotPath, typeof(SpriteRenderer), "m_Sprite"), sprites.ToArray());
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = spec.loop;
            settings.stopTime = length;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>
        /// 샘플을 커브로 쓴다. 전부 같은 값이면 두 키로 줄인다.
        /// <paramref name="stepped"/>면 상수 탄젠트 — 첨부 교체 · 표시 여부처럼 섞이면 안 되는 값이다.
        /// </summary>
        private static void SetCurve(AnimationClip clip, string path, Type type, string property,
                                     float[] times, float[] values, bool stepped = false)
        {
            bool flat = values.All(v => Mathf.Abs(v - values[0]) < 1e-5f);
            Keyframe[] keys = flat
                ? new[] { new Keyframe(0f, values[0]), new Keyframe(times[times.Length - 1], values[0]) }
                : times.Select((t, i) => new Keyframe(t, values[i])).ToArray();

            var curve = new AnimationCurve(keys);
            var mode = stepped ? AnimationUtility.TangentMode.Constant : AnimationUtility.TangentMode.Linear;
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, mode);
                AnimationUtility.SetKeyRightTangentMode(curve, i, mode);
            }

            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), curve);
        }

        // ── 컨트롤러 ────────────────────────────────────

        /// <summary>
        /// 상태 이름 → 클립으로 컨트롤러를 짓는다. 상태는 전부 writeDefaultValues 꺼짐, 기본 상태는 Idle.
        /// 있던 상태는 지우고 다시 만든다(애셋 GUID는 유지).
        /// </summary>
        public static AnimatorController BuildController(string path, IList<KeyValuePair<string, AnimationClip>> states)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState s in machine.states.ToArray()) machine.RemoveState(s.state);

            foreach (var pair in states)
            {
                AnimatorState state = machine.AddState(pair.Key);
                state.motion = pair.Value;
                state.writeDefaultValues = false;
                if (pair.Key == "Idle") machine.defaultState = state;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>공용 엔티티 컨트롤러의 상태 이름들. 컷아웃 컨트롤러도 같은 이름을 다 가져야 한다.</summary>
        public static List<string> SharedStateNames(string sharedControllerPath)
        {
            var shared = AssetDatabase.LoadAssetAtPath<AnimatorController>(sharedControllerPath);
            if (shared == null) throw new InvalidOperationException($"[Cutout] 공용 컨트롤러가 없다: {sharedControllerPath}");
            return shared.layers[0].stateMachine.states.Select(s => s.state.name).ToList();
        }

        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
