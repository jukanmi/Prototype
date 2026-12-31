using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    internal sealed class CombatDebugOverlay
    {
        private const float RowHeight = 19f;
        private const int CircleSegments = 12;
        private static readonly Color Accent = new Color(0.33f, 1f, 0.78f);
        private static readonly Color AllyHurtbox = new Color(0.37f, 0.75f, 1f);
        private static readonly Color EnemyHurtbox = new Color(1f, 0.58f, 0.32f);

        private readonly Vector3[] corners = new Vector3[8];
        private readonly Plane[] frustum = new Plane[6];
        private readonly List<Collider> bodyColliders = new List<Collider>();
        private GUIStyle hurtboxLabel;

        internal static string HitboxDimensions(Collider collider)
        {
            if (collider is BoxCollider box)
            {
                Vector3 size = box.size;
                Transform t = box.transform;
                var worldSize = new Vector3(t.TransformVector(size.x, 0f, 0f).magnitude,
                                            t.TransformVector(0f, size.y, 0f).magnitude,
                                            t.TransformVector(0f, 0f, size.z).magnitude);
                return $"Box {FormatSize(worldSize)}";
            }

            return $"{collider.GetType().Name} bounds {FormatSize(collider.bounds.size)}";
        }

        private static string FormatSize(Vector3 size) => $"{size.x:0.##} x {size.y:0.##} x {size.z:0.##}";

        internal int Draw(Dictionary<Collider, Attack> hitboxes, HashSet<Combat> bodies, bool showHitboxes, bool showHurtboxes)
        {
            Camera camera = Camera.main;
            if (camera == null) return 0;

            hurtboxLabel ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                fontStyle = FontStyle.Bold
            };
            int previousDepth = GUI.depth;
            GUI.depth = -100;

            int hurtboxCount = DrawHurtboxes(camera, bodies, showHurtboxes);
            if (showHitboxes)
                foreach (Collider collider in hitboxes.Keys)
                    if (IsLive(collider)) DrawBox(camera, collider, Accent);

            GUI.depth = previousDepth;
            return hurtboxCount;
        }

        internal static bool IsLive(Collider collider)
            => collider != null && collider.enabled && collider.gameObject.activeInHierarchy;

        private static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private int DrawHurtboxes(Camera camera, HashSet<Combat> bodies, bool draw)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, frustum);
            int count = 0;
            foreach (Combat body in bodies)
            {
                if (body == null || !body.gameObject.activeInHierarchy || body.IsDead) continue;
                Entity owner = body.Owner;
                if (owner == null) continue;

                Color color = owner.Faction == Faction.Enemy ? EnemyHurtbox : AllyHurtbox;
                // EntranceGuard와 Entity.HurtboxSize가 읽는 몸통 콜라이더를 그대로 표시한다.
                owner.GetComponents(bodyColliders);
                foreach (Collider collider in bodyColliders)
                {
                    if (!IsLive(collider) || collider.isTrigger) continue;
                    Bounds bounds = collider.bounds;
                    if (!GeometryUtility.TestPlanesAABB(frustum, bounds)) continue;

                    count++;
                    if (!draw) continue;
                    string dimensions;
                    if (collider is CapsuleCollider capsule)
                    {
                        var shape = new CapsuleShape(capsule, bounds);
                        DrawCapsule(camera, in shape, color);
                        dimensions = $"Capsule {FormatSize(shape.Size)}";
                    }
                    else
                    {
                        DrawBox(camera, collider, color);
                        dimensions = HitboxDimensions(collider);
                    }

                    Vector3 top = bounds.center + Vector3.up * bounds.extents.y;
                    Vector3 screen = camera.WorldToScreenPoint(top);
                    if (screen.z < camera.nearClipPlane) continue;

                    hurtboxLabel.normal.textColor = color;
                    GUI.Label(new Rect(screen.x - 120f, Screen.height - screen.y - RowHeight, 240f, RowHeight),
                              $"{owner.name}  {dimensions}", hurtboxLabel);
                }
                bodyColliders.Clear();
            }

            return count;
        }

        private void DrawBox(Camera camera, Collider collider, Color color)
        {
            BoxCollider box = collider as BoxCollider;
            Bounds bounds = box != null ? new Bounds(box.center, box.size) : collider.bounds;
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            for (int i = 0; i < corners.Length; i++)
            {
                var point = new Vector3((i & 1) == 0 ? min.x : max.x,
                                        (i & 2) == 0 ? min.y : max.y,
                                        (i & 4) == 0 ? min.z : max.z);
                corners[i] = camera.WorldToScreenPoint(box != null ? box.transform.TransformPoint(point) : point);
            }

            // 각 꼭짓점에서 한 축씩만 바꿔 12개 모서리를 한 번씩 그린다.
            for (int axis = 1; axis <= 4; axis <<= 1)
            {
                for (int i = 0; i < corners.Length; i++)
                    if ((i & axis) == 0) DrawEdge(corners[i], corners[i | axis], camera.nearClipPlane, color);
            }
        }

        private static void DrawCapsule(Camera camera, in CapsuleShape shape, Color color)
        {
            Vector3 side = Vector3.Cross(shape.Axis, camera.transform.forward).normalized;
            if (side == Vector3.zero) side = shape.Side;
            Vector3 front = Vector3.Cross(shape.Axis, side) * shape.Radius;
            side *= shape.Radius;

            Vector3 top = shape.Center + shape.Axis * shape.HalfSegment;
            Vector3 bottom = shape.Center - shape.Axis * shape.HalfSegment;
            DrawArc(camera, top, side, front, Mathf.PI * 2f, CircleSegments, color);
            if (shape.HalfSegment > 0f)
            {
                DrawArc(camera, bottom, side, front, Mathf.PI * 2f, CircleSegments, color);
                DrawWorldEdge(camera, top + side, bottom + side, color);
                DrawWorldEdge(camera, top - side, bottom - side, color);
            }

            Vector3 cap = shape.Axis * shape.Radius;
            DrawArc(camera, top, side, cap, Mathf.PI, CircleSegments / 2, color);
            DrawArc(camera, bottom, side, -cap, Mathf.PI, CircleSegments / 2, color);
        }

        private static void DrawArc(Camera camera, Vector3 center, Vector3 from, Vector3 toward,
                                    float radians, int segments, Color color)
        {
            Vector3 prev = center + from;
            for (int i = 1; i <= segments; i++)
            {
                float angle = radians * i / segments;
                Vector3 point = center + from * Mathf.Cos(angle) + toward * Mathf.Sin(angle);
                DrawWorldEdge(camera, prev, point, color);
                prev = point;
            }
        }

        private static void DrawWorldEdge(Camera camera, Vector3 a, Vector3 b, Color color)
            => DrawEdge(camera.WorldToScreenPoint(a), camera.WorldToScreenPoint(b), camera.nearClipPlane, color);

        private static void DrawEdge(Vector3 a, Vector3 b, float near, Color color)
        {
            if (a.z < near || b.z < near) return;

            var start = new Vector2(a.x, Screen.height - a.y);
            var delta = new Vector2(b.x - a.x, a.y - b.y);
            if (delta.sqrMagnitude < 1f) return;

            Matrix4x4 previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
            Fill(new Rect(start.x, start.y - 0.75f, delta.magnitude, 1.5f), color);
            GUI.matrix = previous;
        }

        private readonly struct CapsuleShape
        {
            internal readonly Vector3 Center;
            internal readonly Vector3 Axis;
            internal readonly Vector3 Side;
            internal readonly Vector3 Size;
            internal readonly float Radius;
            internal readonly float HalfSegment;

            internal CapsuleShape(CapsuleCollider capsule, Bounds bounds)
            {
                Transform t = capsule.transform;
                int direction = capsule.direction;
                Vector3 axis = Vector3.zero;
                axis[direction] = 1f;
                Vector3 side = Vector3.zero;
                side[(direction + 1) % 3] = 1f;
                Axis = t.TransformDirection(axis);
                Side = t.TransformDirection(side);

                // 비균일 스케일로 구가 되는 경우도 물리 엔진이 만든 표면에서 치수를 읽는다.
                Center = bounds.center;
                float probe = bounds.extents.magnitude + 1f;
                Radius = Vector3.Dot(capsule.ClosestPoint(Center + Side * probe) - Center, Side);
                float halfHeight = Vector3.Dot(capsule.ClosestPoint(Center + Axis * probe) - Center, Axis);
                HalfSegment = Mathf.Max(0f, halfHeight - Radius);

                Vector3 size = Vector3.one * (Radius * 2f);
                size[direction] += HalfSegment * 2f;
                Size = size;
            }
        }
    }
}
