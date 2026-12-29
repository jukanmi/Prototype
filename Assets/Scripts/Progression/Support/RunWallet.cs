using System;

namespace Prototype
{
    /// <summary>
    /// 한 런의 골드 지갑. <see cref="RunProgression"/>이 소유하며, 씬을 넘어 살아남는다.
    ///
    /// 전투 클리어 금화 · 스크롤 · 이벤트로 들어오고 상점 · 이벤트에서 나간다.
    /// 음수 잔액과 잔액 초과 지출을 여기서 막는다.
    /// </summary>
    public sealed class RunWallet
    {
        /// <summary>현재 보유 골드.</summary>
        public int Gold { get; private set; }

        /// <summary>골드가 바뀌면 발화.</summary>
        public event Action OnChanged;

        public void Add(int amount)
        {
            if (amount <= 0) return;

            Gold += amount;
            OnChanged?.Invoke();
        }

        /// <summary>
        /// 가진 만큼만 쓴다. 모자라면 한 푼도 안 빠지고 거짓이다 —
        /// 음수 골드를 허용하면 "사지도 못한 물건 값이 빚으로 남는" 상태가 생긴다.
        /// </summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || amount > Gold) return false;
            if (amount == 0) return true;

            Gold -= amount;
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>새 런 초기화.</summary>
        public void Clear()
        {
            Gold = 0;
            OnChanged?.Invoke();
        }
    }
}
