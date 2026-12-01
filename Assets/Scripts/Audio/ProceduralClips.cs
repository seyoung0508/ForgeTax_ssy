using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 효과음 파일이 없을 때 쓰는 합성음. 실행할 때 한 번 만들어 둔다.
    /// 실제 파일을 AudioManager에 넣으면 그쪽을 쓴다.
    /// </summary>
    public static class ProceduralClips
    {
        const int Rate = 44100;

        /// <summary>모루 금속음: 비조화 배음 몇 개 + 짧은 타격 잡음.</summary>
        public static AudioClip AnvilClang()
        {
            float[] partials = { 1f, 2.76f, 5.40f, 8.93f };
            float[] amps = { 0.55f, 0.3f, 0.18f, 0.1f };
            float[] decays = { 5f, 7f, 11f, 16f };
            return Make("Proc_AnvilClang", 0.7f, (t, i) =>
            {
                float s = 0f;
                for (int k = 0; k < partials.Length; k++)
                    s += amps[k] * Mathf.Sin(2f * Mathf.PI * 880f * partials[k] * t) * Mathf.Exp(-decays[k] * t);
                s += Noise(i) * Mathf.Exp(-180f * t) * 0.6f; // 망치가 닿는 '딱'
                return s;
            });
        }

        /// <summary>파괴음: 넓은 잡음 + 낮은 쿵.</summary>
        public static AudioClip Crash()
        {
            return Make("Proc_Crash", 0.9f, (t, i) =>
            {
                float noise = Noise(i) * Mathf.Exp(-6f * t) * 0.7f;
                float thud = Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-9f * t) * 0.6f;
                float ring = Mathf.Sin(2f * Mathf.PI * 1430f * t) * Mathf.Exp(-14f * t) * 0.15f;
                return noise + thud + ring;
            });
        }

        /// <summary>담금질 '치익': 저역 통과한 잡음.</summary>
        public static AudioClip Hiss()
        {
            float lp = 0f;
            return Make("Proc_Hiss", 1.0f, (t, i) =>
            {
                lp += (Noise(i) - lp) * 0.35f;
                float env = Mathf.Min(1f, t * 40f) * Mathf.Exp(-3f * t);
                return lp * env * 0.8f;
            });
        }

        /// <summary>종소리: 길게 울리는 배음.</summary>
        public static AudioClip Bell()
        {
            float[] partials = { 1f, 2f, 2.4f, 3f, 4.2f };
            float[] amps = { 0.5f, 0.3f, 0.2f, 0.12f, 0.08f };
            return Make("Proc_Bell", 2.0f, (t, i) =>
            {
                float s = 0f;
                for (int k = 0; k < partials.Length; k++)
                    s += amps[k] * Mathf.Sin(2f * Mathf.PI * 523.25f * partials[k] * t) * Mathf.Exp(-(1.5f + k) * t);
                return s;
            });
        }

        delegate float Sample(float time, int index);

        static AudioClip Make(string name, float seconds, Sample sample)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float peak = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                data[i] = sample(i / (float)Rate, i);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float norm = 0.9f / peak;
            for (int i = 0; i < n; i++) data[i] *= norm;
            AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>결정적 잡음 (-1~1). 매번 같은 소리가 나도록 해시로 만든다.</summary>
        static float Noise(int i)
        {
            unchecked
            {
                uint h = (uint)i * 747796405u + 2891336453u;
                h = ((h >> (int)((h >> 28) + 4u)) ^ h) * 277803737u;
                h = (h >> 22) ^ h;
                return (h & 0xFFFF) / 32767.5f - 1f;
            }
        }
    }
}
