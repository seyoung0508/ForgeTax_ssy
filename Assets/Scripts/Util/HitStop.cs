using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 타격 순간 시간을 잠깐 거의 멈춰 손맛을 만든다.
    /// 규칙 타이머(쿨다운, 광열, 온도)는 scaled 시간이라 같이 멈추고, 카메라·UI 트윈은 unscaled라 계속 움직인다.
    /// </summary>
    public static class HitStop
    {
        const float SlowScale = 0.05f;
        static Tween _restore;
        static float _until;

        public static void Play(float seconds)
        {
            if (seconds <= 0f) return;
            float now = Time.unscaledTime;
            // 이미 더 긴 히트스탑이 진행 중이면 그대로 둔다.
            if (_restore != null && _restore.IsActive() && now + seconds <= _until) return;

            _until = now + seconds;
            _restore?.Kill();
            Time.timeScale = SlowScale;
            _restore = DOVirtual.DelayedCall(seconds, () => Time.timeScale = 1f, true);
        }

        /// <summary>씬 전환·재시작 때 시간 배율을 원래대로 돌린다.</summary>
        public static void Reset()
        {
            _restore?.Kill();
            _restore = null;
            Time.timeScale = 1f;
        }
    }
}
