using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 화덕 불빛이 은은하게 일렁인다 (DOTween). Point Light에 붙인다.
    /// 짧은 간격으로 밝기·색·위치를 무작위 목표로 부드럽게 옮기는 것을 반복한다.
    /// 풀무를 밟으면 Boost로 전체 밝기가 올라간다 (FurnaceController가 호출).
    /// </summary>
    [RequireComponent(typeof(Light))]
    public sealed class FireLightFlicker : MonoBehaviour
    {
        [Header("밝기")]
        [Tooltip("기본 밝기. 0 이하면 Light 컴포넌트에 원래 설정된 Intensity를 쓴다")]
        [SerializeField] float baseIntensity = -1f;
        [Tooltip("일렁임 폭 (0.3 = ±30%)")]
        [Range(0f, 1f)] [SerializeField] float flickerAmount = 0.3f;
        [SerializeField] float boostMultiplier = 2.3f;

        [Header("속도 (초, 한 번 일렁이는 데 걸리는 시간 범위)")]
        [SerializeField] Vector2 stepTime = new Vector2(0.07f, 0.2f);

        [Header("색")]
        [SerializeField] Color colorA = new Color(1f, 0.42f, 0.12f);
        [SerializeField] Color colorB = new Color(1f, 0.6f, 0.25f);

        [Header("위치 흔들림 (그림자가 살아 움직임)")]
        [SerializeField] float positionWobble = 0.03f;

        Light _light;
        Vector3 _home;
        float _boost = 1f;
        float _boostTarget = 1f;
        Sequence _step;

        public float BaseIntensity
        {
            get => baseIntensity;
            set => baseIntensity = value;
        }

        void Awake()
        {
            _light = GetComponent<Light>();
            _home = transform.localPosition;
            if (baseIntensity <= 0f) baseIntensity = Mathf.Max(0.1f, _light.intensity);
        }

        void OnEnable() => Next();

        void OnDisable()
        {
            _step?.Kill();
            transform.localPosition = _home;
        }

        /// <summary>풀무를 밟는 동안 true.</summary>
        public void SetBoost(bool on) => _boostTarget = on ? boostMultiplier : 1f;

        void Next()
        {
            if (!isActiveAndEnabled) return;
            _boost = Mathf.Lerp(_boost, _boostTarget, 0.5f);

            float duration = Random.Range(stepTime.x, stepTime.y);
            float intensity = baseIntensity * _boost * (1f + Random.Range(-flickerAmount, flickerAmount));
            Color color = Color.Lerp(colorA, colorB, Random.value);
            Vector3 pos = _home + Random.insideUnitSphere * positionWobble;

            _step = DOTween.Sequence().SetLink(gameObject);
            _step.Join(_light.DOIntensity(intensity, duration).SetEase(Ease.InOutSine));
            _step.Join(_light.DOColor(color, duration).SetEase(Ease.InOutSine));
            if (positionWobble > 0f) _step.Join(transform.DOLocalMove(pos, duration).SetEase(Ease.InOutSine));
            _step.OnComplete(Next);
        }
    }
}
