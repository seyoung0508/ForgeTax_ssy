using System;
using System.Collections.Generic;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 한 오브젝트 아래의 모든 MeshRenderer / SkinnedMeshRenderer를 모아 한꺼번에 색을 바꾼다.
    /// 기본 도형이든 외부 3D 모델이든 똑같이 동작하므로, 자식 모델을 갈아끼워도 하이라이트·발광 코드가 그대로 쓰인다.
    ///  - 머티리얼은 MaterialPropertyBlock으로만 바꾼다 (텍스처·원래 색 보존).
    ///  - 외부 모델 머티리얼은 Emission 키워드가 꺼져 있는 경우가 많아서, 필요하면 처음 한 번 켜 준다.
    /// </summary>
    public sealed class RendererGroup
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int ColorId = Shader.PropertyToID("_Color");
        public static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // Unity는 컴포넌트 생성 중(정적·필드 초기화)에 네이티브 객체를 만들 수 없으므로 처음 쓸 때 만든다.
        static MaterialPropertyBlock _block;
        static MaterialPropertyBlock Block => _block ??= new MaterialPropertyBlock();

        readonly List<Renderer> _renderers = new List<Renderer>();
        readonly Dictionary<Renderer, Color> _baseColors = new Dictionary<Renderer, Color>();

        public IReadOnlyList<Renderer> Renderers => _renderers;
        public int Count => _renderers.Count;

        /// <summary>
        /// root 아래 렌더러를 모은다. 검(SwordObject), 유물 카드, 3D 글자, 파티클은 기본으로 뺀다.
        /// include로 추가 조건을 줄 수 있다. enableEmission이면 Emission 키워드가 꺼진 머티리얼을 켠다.
        /// </summary>
        public static RendererGroup Collect(Transform root, Func<Renderer, bool> include = null, bool enableEmission = true,
            bool skipNestedSwords = true)
        {
            var group = new RendererGroup();
            if (root == null) return group;
            SwordObject ownSword = root.GetComponentInParent<SwordObject>();

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (r.GetComponent<TMPro.TMP_Text>() != null) continue;
                if (r.GetComponentInParent<RelicCard>() != null && root.GetComponentInParent<RelicCard>() == null) continue;
                if (skipNestedSwords)
                {
                    SwordObject s = r.GetComponentInParent<SwordObject>();
                    if (s != null && s != ownSword) continue;
                }
                if (include != null && !include(r)) continue;
                group.Add(r, enableEmission);
            }
            return group;
        }

        public void Add(Renderer r, bool enableEmission = true)
        {
            if (r == null || _baseColors.ContainsKey(r)) return;
            _renderers.Add(r);
            _baseColors[r] = ReadBaseColor(r.sharedMaterial);
            if (enableEmission) EnsureEmissionKeyword(r);
        }

        public void Clear()
        {
            _renderers.Clear();
            _baseColors.Clear();
        }

        public Color BaseColorOf(Renderer r) => r != null && _baseColors.TryGetValue(r, out Color c) ? c : Color.white;

        /// <summary>발광색만 바꾼다 (원래 색·텍스처는 그대로).</summary>
        public void SetEmission(Color emission)
        {
            foreach (Renderer r in _renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(Block);
                Block.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(Block);
            }
        }

        /// <summary>기본색까지 덮어쓴다 (기본 도형용 또는 잠깐의 번쩍임용).</summary>
        public void SetColors(Color baseColor, Color emission)
        {
            foreach (Renderer r in _renderers) SetColors(r, baseColor, emission);
        }

        public static void SetColors(Renderer r, Color baseColor, Color emission)
        {
            if (r == null) return;
            r.GetPropertyBlock(Block);
            Block.SetColor(BaseColorId, baseColor);
            Block.SetColor(ColorId, baseColor);
            Block.SetColor(EmissionColorId, emission);
            r.SetPropertyBlock(Block);
        }

        /// <summary>
        /// 0~1: 원래 색에서 flashColor 쪽으로 섞는다. 1이면 하얗게 번쩍. 0이 되면 덮어쓴 값을 모두 지운다.
        /// </summary>
        public void Flash(float amount, Color flashColor, float intensity, Color restEmission)
        {
            foreach (Renderer r in _renderers)
            {
                if (r == null) continue;
                if (amount <= 0f)
                {
                    Block.Clear();
                    Block.SetColor(EmissionColorId, restEmission);
                    r.SetPropertyBlock(Block);
                    continue;
                }
                Color b = Color.Lerp(BaseColorOf(r), Color.white, amount);
                Color e = Color.Lerp(restEmission, flashColor * intensity, amount);
                SetColors(r, b, e);
            }
        }

        /// <summary>그룹 전체를 target 기준 로컬 좌표로 감싸는 상자 (메쉬 경계 기준이라 회전에 영향받지 않음).</summary>
        public bool TryGetLocalBounds(Transform space, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (Renderer r in _renderers)
            {
                if (r == null) continue;
                Bounds local;
                if (r is SkinnedMeshRenderer skinned) local = skinned.localBounds;
                else
                {
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    local = mf.sharedMesh.bounds;
                }
                Vector3 c = local.center, e = local.extents;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                    Vector3 p = space.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            return any;
        }

        static Color ReadBaseColor(Material m)
        {
            if (m == null) return Color.white;
            if (m.HasProperty(BaseColorId)) return m.GetColor(BaseColorId);
            if (m.HasProperty(ColorId)) return m.GetColor(ColorId);
            return Color.white;
        }

        /// <summary>Emission 키워드가 꺼진 머티리얼이 있으면 이 렌더러용 복사본을 만들어 켠다 (한 번만).</summary>
        static void EnsureEmissionKeyword(Renderer r)
        {
            Material[] shared = r.sharedMaterials;
            bool needs = false;
            foreach (Material m in shared)
                if (m != null && m.HasProperty(EmissionColorId) && !m.IsKeywordEnabled("_EMISSION")) { needs = true; break; }
            if (!needs) return;

            Material[] instances = r.materials; // 이 렌더러 전용 복사본
            foreach (Material m in instances)
            {
                if (m == null || !m.HasProperty(EmissionColorId) || m.IsKeywordEnabled("_EMISSION")) continue;
                m.EnableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, Color.black); // 꺼져 있던 발광이 갑자기 켜지지 않게
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
        }
    }
}
