using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 한 시스템의 밸런스 숫자. 시스템마다 하나씩 물려받는다.
    /// 칸은 <c>private</c>에 읽기 전용 프로퍼티로 연다 — 에디터에서는 플레이 중에 바뀐 에셋 값이 플레이를 꺼도 남는다.
    /// </summary>
    public abstract class BalanceAsset : ScriptableObject
    {
    }

    /// <summary>
    /// 밸런스 에셋을 읽는 창구. 새 시스템은 <see cref="BalanceAsset"/>을 물려받은 클래스와
    /// 그 이름의 에셋(<c>Assets/Data/Resources/Balance/</c>)만 더하면 된다. 여기는 고치지 않는다.
    /// </summary>
    public static class Balance
    {
        public const string Folder = "Balance/";

        private static readonly Dictionary<Type, BalanceAsset> cache = new Dictionary<Type, BalanceAsset>();

        /// <summary>
        /// 에셋이 없으면 오류를 찍고 클래스에 적힌 기본값으로 돈다.
        /// 유니티가 막으므로 <see cref="MonoBehaviour"/>의 필드 초기화나 생성자에서는 부르지 않는다.
        /// </summary>
        public static T Get<T>() where T : BalanceAsset
        {
            // 씬을 바꿀 때 내려간 에셋은 null로 보인다. 그때는 다시 읽는다.
            if (cache.TryGetValue(typeof(T), out BalanceAsset found) && found != null) return (T)found;

            T asset = Resources.Load<T>(Folder + typeof(T).Name);
            if (asset == null)
            {
                Debug.LogError($"[Balance] Resources/{Folder}{typeof(T).Name}.asset 이 없다. 기본값으로 돈다.");
                asset = ScriptableObject.CreateInstance<T>();
            }

            cache[typeof(T)] = asset;
            return asset;
        }

        /// <summary>Domain Reload가 꺼져 있으면 static이 플레이 세션을 넘어 살아남는다.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => cache.Clear();
    }
}
