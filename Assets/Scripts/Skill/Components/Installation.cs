using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 설치기의 몸. 실체(렌더러)는 없다 — 설치 지점에 서서 <see cref="SkillData.hitDataList"/>를
    /// <see cref="SkillData.HitTime"/> 타임라인대로 터뜨리고, 다 쏘면 스스로 사라진다.
    ///
    /// 시전자 상태와 <b>분리</b>돼 있다. 시전자는 설치만 하고 castTime + recoveryTime 뒤에 풀려나므로
    /// 불릿타임이면 다음 슬롯이 도는 동안 여기서 후속타가 겹쳐 나간다.
    /// 시계는 <see cref="TimeControl.DeltaTime"/> — 컷인 정지 · 불릿타임 배율을 그대로 따른다.
    ///
    /// 시전자가 죽으면 <see cref="Combat.Attack"/>이 false를 돌려 헛침이 된다. 무대에서 내려가
    /// 비활성이어도 Attack은 순수 메서드라 그대로 나간다.
    /// </summary>
    public class Installation : MonoBehaviour
    {
        private static readonly List<Installation> live = new List<Installation>();

        /// <summary>지금 서 있는 설치기 전부. <see cref="SkillRangeIndicator"/>가 범위를 그릴 때 훑는다.</summary>
        public static IReadOnlyList<Installation> Live => live;

        private SkillData data;
        private SkillContext ctx;
        private Vector3 center;
        private float timer;
        private TimeDomain domain;
        /// <summary>
        /// 총공격이 기다려야 할 설치기가 남았는지. <b>장판은 기다리지 않는다</b> —
        /// 몇 초씩 남아 다음 스킬과 겹치는 게 장판의 쓰임이고, 성역 붕괴가 터뜨릴 것도 남아 있어야 한다.
        /// </summary>
        public static bool HasCastEffects
        {
            get
            {
                foreach (var inst in live)
                    if (inst != null && !inst.IsDone && !inst.data.IsField && inst.domain == TimeDomain.Cast) return true;
                return false;
            }
        }
        public static void CancelCastEffects()
        {
            foreach (var inst in live.ToArray())
                if (inst != null && inst.domain == TimeDomain.Cast) { live.Remove(inst); Destroy(inst.gameObject); }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            live.Clear();
            amplified.Clear();
        }

        /// <summary>지금까지 낸 타 수. 로그 · 테스트용.</summary>
        public int Fired { get; private set; }

        public bool IsDone => data == null || data.hitDataList == null || Fired >= data.hitDataList.Count;

        /// <summary>장판이 사라지는 시각. 장판이 아니면 마지막 타 시각이다.</summary>
        private float EndTime
        {
            get
            {
                float last = data.HitTime(data.hitDataList.Count - 1);
                return data.IsField ? Mathf.Max(last, data.HitTime(0) + data.installDuration) : last;
            }
        }

        /// <summary>칠 것도 다 치고 남을 시간도 다 지났는지.</summary>
        private bool IsExpired => IsDone && (data == null || !data.IsField || timer >= EndTime);

        /// <summary>깔려서 효과를 내는 장판인지. 선딜 중에는 아직 아니다.</summary>
        private bool IsActiveField => data != null && data.IsField && data.hitDataList.Count > 0
                                      && timer >= data.HitTime(0) && !IsExpired;

        /// <summary>성역 붕괴가 터뜨릴 수 있는 장판인지. 마법사의 얼음 감옥은 빠진다.</summary>
        private bool IsDetonatable => IsActiveField && data.role == Role.Tanker;

        /// <summary>아직 안 나간 타의 피해 합. 기폭할 때 한꺼번에 정산한다.</summary>
        private float RemainingDamage
        {
            get
            {
                float sum = 0f;
                for (int i = Fired; i < data.hitDataList.Count; i++) sum += data.hitDataList[i].damageData.damage;
                return sum * ctx.DamageScale;
            }
        }

        public static Installation Place(SkillData data, in SkillContext ctx, Vector3 center)
        {
            var go = new GameObject($"[설치기] {data.skillName}");
            go.transform.position = center;

            var inst = go.AddComponent<Installation>();
            inst.data = data;
            inst.ctx = ctx;
            inst.domain = ctx.caster != null ? ctx.caster.TimeDomain : TimeDomain.Battle;
            inst.center = center;
            live.Add(inst);

            BattleLog.Log(LogCategory.Skill,
                $"  └ {data.skillName} 설치 — {center} · 후속 {data.hitDataList?.Count ?? 0}타", ctx.caster);

            return inst;
        }

        private void Update() => Tick(TimeControl.DeltaFor(domain));

        private void OnDestroy()
        {
            live.Remove(this);
            RefreshDamageTaken();
        }

        /// <summary>목록에서 먼저 빼고 지운다. Destroy는 프레임 끝에 돌아서 그사이 또 잡히면 안 된다.</summary>
        private void Remove()
        {
            live.Remove(this);
            RefreshDamageTaken();

            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        // ── 장판 ────────────────────────────────────────

        /// <summary>지금 장판 때문에 더 아픈 몸과 그 배율. 되돌릴 때 이 값으로 나눈다.</summary>
        private static readonly Dictionary<Combat, float> amplified = new Dictionary<Combat, float>();
        private static readonly HashSet<Combat> affected = new HashSet<Combat>();

        /// <summary>
        /// 장판 안팎을 다시 재서 받는 피해 배율을 맞춘다. 겹친 장판은 가장 큰 배율 하나만 남는다(중첩 불가).
        /// 다른 데서 건 배율은 지우지 않도록 덮어쓰지 않고 곱하고 나눈다.
        /// </summary>
        private static void RefreshDamageTaken()
        {
            affected.Clear();
            foreach (Combat c in amplified.Keys) affected.Add(c);

            IReadOnlyList<Entity> enemies = BattleRegistry.Enemies;
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] != null && enemies[i].Combat != null) affected.Add(enemies[i].Combat);

            foreach (Combat c in affected)
            {
                if (c == null) { amplified.Remove(c); continue; }

                float want = DamageTakenAt(c);
                float now = amplified.TryGetValue(c, out float held) ? held : 1f;
                if (Mathf.Approximately(want, now)) continue;

                c.IncomingDamageScale = c.IncomingDamageScale / now * want;
                if (want > 1f) amplified[c] = want;
                else amplified.Remove(c);
            }
        }

        private static float DamageTakenAt(Combat c)
        {
            float scale = 1f;
            foreach (Installation inst in live)
                if (inst != null && inst.IsActiveField && inst.data.installDamageTaken > scale && inst.Contains(c))
                    scale = inst.data.installDamageTaken;
            return scale;
        }

        /// <summary>몸이 장판 안에 있는지. <see cref="Strike"/>의 판정과 같은 모양을 본다.</summary>
        private bool Contains(Combat c)
        {
            if (c.Physics == null) return false;

            Vector3 d = c.Physics.GroundPosition - center;
            HitData first = data.hitDataList[0];
            if (!first.HasCastRange || ctx.caster == null)
            {
                d.y = 0f;
                float r = data.RadiusFor(in first);
                return d.sqrMagnitude <= r * r;
            }

            Vector3 half = Vector3.Scale(ctx.caster.HurtboxSize, first.castRangeScale) * 0.5f;
            return Mathf.Abs(d.x) <= half.x && Mathf.Abs(d.z) <= half.z
                && Mathf.Abs(d.y + c.Physics.Height * 0.5f) <= half.y;
        }

        /// <summary>터뜨릴 수 있는 가장 가까운 장판의 중심.</summary>
        public static bool TryNearestField(Vector3 from, out Vector3 field)
        {
            field = default;
            float best = float.MaxValue;
            foreach (Installation inst in live)
            {
                if (inst == null || !inst.IsDetonatable) continue;
                float sqr = (inst.center - from).sqrMagnitude;
                if (sqr >= best) continue;
                best = sqr;
                field = inst.center;
            }
            return best < float.MaxValue;
        }

        /// <summary>
        /// 탱커의 활성 장판을 전부 터뜨리고 없앤다. 범위는 장판마다 자기 것을 쓴다.
        /// 피해는 <paramref name="hit"/>에 그 장판의 <b>남은 틱 피해</b>를 더한 값이다.
        /// 다 때린 뒤에 지운다 — 먼저 지우면 뒤 장판이 터질 때 받는 피해 증가가 이미 빠져 있다.
        /// </summary>
        /// <returns>터뜨린 장판 수.</returns>
        public static int DetonateFields(Combat attacker, in HitData hit, in SkillVfx style)
        {
            var fields = new List<Installation>();
            foreach (Installation inst in live)
                if (inst != null && inst.IsDetonatable) fields.Add(inst);

            foreach (Installation inst in fields)
            {
                HitData blast = hit;
                blast.castRangeScale = inst.data.hitDataList[0].castRangeScale;
                blast.damageData.damage += inst.RemainingDamage;
                BattleVfxSink.Current?.Cast(inst.center, inst.data.radius, in style);
                inst.Strike(attacker, in blast, in style);
            }

            foreach (Installation inst in fields) inst.Remove();
            return fields.Count;
        }

        /// <summary>
        /// 다음 타가 터질 자리. 시전자는 이미 풀려나 <see cref="SkillState.TryGetRangePreview"/>가
        /// 못 그리므로 설치기가 직접 답한다 — 마지막 타까지 계속 보인다.
        /// progress는 전체 타임라인 기준이라 원이 차오르는 속도가 곧 남은 시간이다.
        /// </summary>
        public bool TryGetRangePreview(out AttackRangePreview range)
        {
            range = default;
            if (IsExpired) return false;

            // 장판은 마지막 타 뒤에도 남는다. 그동안은 마지막 타의 범위를 계속 그린다.
            HitData next = data.hitDataList[Mathf.Min(Fired, data.hitDataList.Count - 1)];
            float end = Mathf.Max(0.01f, EndTime);
            float progress = Mathf.Clamp01(timer / end);

            if (next.HasCastRange && ctx.caster != null)
            {
                Vector3 hurtbox = ctx.caster.HurtboxSize;
                Vector3 size = new Vector3(hurtbox.x * next.castRangeScale.x,
                                           hurtbox.y * next.castRangeScale.y,
                                           hurtbox.z * next.castRangeScale.z);
                range = AttackRangePreview.FromBox(center, Vector3.forward, Vector3.zero, size, 0f, progress);
                return true;
            }

            range = AttackRangePreview.FromCircle(center, data.RadiusFor(in next), progress);
            return true;
        }

        /// <summary>public인 이유는 에디트모드 테스트가 Update 없이 직접 펌프하기 위해서다.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            timer += dt;

            // 타격보다 먼저 맞춘다 — 장판이 깔리는 첫 타부터 더 아파야 한다.
            if (data != null && data.IsField) RefreshDamageTaken();

            while (!IsDone && timer >= data.HitTime(Fired))
                Fire();

            if (IsExpired) Remove();
        }

        /// <summary>설치 지점을 한 번 때린다. 범위를 적은 타는 상자, 아니면 원이다.</summary>
        private int Strike(Combat attacker, in HitData hit, in SkillVfx style)
        {
            if (hit.HasCastRange && ctx.caster != null)
                return EffectUtil.BoxStrike(center, Vector3.Scale(ctx.caster.HurtboxSize, hit.castRangeScale),
                                            Vector3.forward, attacker, in hit, in style);

            // ponytail: 중심 높이는 지면 고정 — 띄운 적이 radius 밖으로 뜨면 빗나간다.
            // 필요해지면 SkillState.FireArea처럼 대상 고도를 더한다.
            return EffectUtil.AreaStrike(center, data.RadiusFor(in hit), attacker, in hit, in style);
        }

        private void Fire()
        {
            ctx.hitIndex = Fired;
            HitData hit = data.hitDataList[Fired];

            // 카드 배율(황금 카드)은 SkillState.FireNextHit와 같은 자리에서 곱한다.
            hit.damageData.damage *= ctx.DamageScale;
            hit.damageData.label = data.skillName;

            // 타별 반경 — 조여드는 균열처럼 타마다 다를 수 있다. 차징 배율도 같이 곱한다.
            float radius = data.RadiusFor(in hit);

            SkillVfx style = data.vfx.AsSkill();

            // 실체가 없으니 타격마다 한 번 번쩍여 "여기서 나갔다"를 보여 준다.
            BattleVfxSink.Current?.Cast(center, radius, in style);

            int hits = 0;
            VictimEffects.Strike(data, in ctx, () => hits = Strike(ctx.CasterCombat, in hit, in style));

            Fired++;

            if (hits == 0)
                BattleLog.Log(LogCategory.Skill,
                    $"  └ {data.skillName} 설치기 {Fired}/{data.hitDataList.Count}타 — 반경 {radius:0.#} 안에 적 없음, 헛침", ctx.caster);
            else
                BattleLog.Log(LogCategory.Skill,
                    $"  └ {data.skillName} 설치기 {Fired}/{data.hitDataList.Count}타 발동 (t={timer:0.##}s, {hits}명)", ctx.caster);
        }
    }
}
