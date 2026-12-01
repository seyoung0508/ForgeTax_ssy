using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 파티클 에셋 없이 작은 큐브로 불꽃을 튀긴다. 개수가 적어서 풀링 없이 생성·삭제한다.
    /// </summary>
    public static class SparkBurst
    {
        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        public static void Emit(Vector3 origin, Color color, int count, float speed = 1.2f, float size = 0.02f)
        {
            Color emission = color * 6f;
            for (int i = 0; i < count; i++)
            {
                GameObject spark = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Spark", null);
                Transform t = spark.transform;
                t.position = origin;
                t.localScale = Vector3.one * size * Random.Range(0.6f, 1.3f);
                t.rotation = Random.rotation;
                var r = spark.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                RuntimeMaterials.Apply(r, Block, color, emission);

                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
                float dist = speed * Random.Range(0.15f, 0.45f);
                float life = Random.Range(0.25f, 0.5f);

                Sequence s = DOTween.Sequence().SetLink(spark);
                s.Join(t.DOJump(origin + dir * dist + Vector3.down * 0.15f, dist * 0.5f, 1, life).SetEase(Ease.OutQuad));
                s.Join(t.DOScale(0f, life).SetEase(Ease.InQuad));
                s.OnComplete(() => Object.Destroy(spark));
            }
        }
    }
}
