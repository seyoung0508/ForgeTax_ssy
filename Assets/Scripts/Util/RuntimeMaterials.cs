using UnityEngine;
using UnityEngine.Rendering;

namespace Smithy
{
    /// <summary>
    /// 런타임에 만드는 오브젝트(검, 파편, 불꽃)가 공유하는 URP Lit 머티리얼과
    /// MaterialPropertyBlock 색 지정 도우미.
    /// </summary>
    public static class RuntimeMaterials
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int ColorId = Shader.PropertyToID("_Color");
        public static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        static Material _lit;

        /// <summary>Emission이 켜진 공용 Lit 머티리얼. 색은 MaterialPropertyBlock으로만 바꾼다.</summary>
        public static Material Lit
        {
            get
            {
                if (_lit != null) return _lit;
                // 빌드에서 셰이더가 빠지지 않도록 Smithy 메뉴 6번이 Resources에 만들어 두는 머티리얼을 먼저 쓴다.
                Material template = Resources.Load<Material>("SmithyRuntimeLit");
                if (template != null)
                {
                    _lit = new Material(template) { name = "Smithy Runtime Lit" };
                    _lit.EnableKeyword("_EMISSION");
                    return _lit;
                }
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                _lit = new Material(shader) { name = "Smithy Runtime Lit" };
                _lit.EnableKeyword("_EMISSION");
                _lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                _lit.SetColor(EmissionColorId, Color.black);
                if (_lit.HasProperty("_Metallic")) _lit.SetFloat("_Metallic", 0.6f);
                if (_lit.HasProperty("_Smoothness")) _lit.SetFloat("_Smoothness", 0.55f);
                return _lit;
            }
        }

        /// <summary>렌더러 하나에 기본색·발광색을 지정한다 (머티리얼 복제 없음).</summary>
        public static void Apply(Renderer r, MaterialPropertyBlock block, Color baseColor, Color emission)
        {
            if (r == null) return;
            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, baseColor);
            block.SetColor(ColorId, baseColor);
            block.SetColor(EmissionColorId, emission);
            r.SetPropertyBlock(block);
        }

        /// <summary>기본 도형을 만들고 콜라이더를 지운다. 검·파편·불꽃처럼 런타임에 만드는 것에 쓴다.</summary>
        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, bool keepCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
            }
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Lit;
            mr.shadowCastingMode = ShadowCastingMode.On;
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }
    }
}
