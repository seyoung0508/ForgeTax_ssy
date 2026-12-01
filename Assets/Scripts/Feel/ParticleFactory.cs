using UnityEngine;
using UnityEngine.Rendering;

namespace Smithy
{
    public enum FeelParticle
    {
        Sparks,     // 노란 불꽃 줄기
        GreatBurst, // 대성공: 크고 밝은 금빛 폭발
        Smoke,      // 회색 연기
        Debris,     // 파괴: 쇳조각(큐브 메쉬)
        Frenzy      // 광열 발동: 붉은 불기둥
    }

    /// <summary>
    /// 파티클 프리팹을 연결하지 않았을 때 쓰는 기본 파티클을 코드로 만든다.
    /// 프리팹을 연결하면 그쪽을 쓴다 (GameFeelManager의 Particle Prefabs).
    /// </summary>
    public static class ParticleFactory
    {
        static Material _material;

        /// <summary>
        /// URP Particles/Unlit 셰이더로 만든 반투명 머티리얼 (없으면 Sprites/Default).
        /// 텍스처가 없어 입자는 네모지만, 작고 빠른 불꽃·파편에는 충분하다. 프리팹을 쓰면 원하는 텍스처로 바꿀 수 있다.
        /// </summary>
        public static Material DefaultMaterial
        {
            get
            {
                if (_material != null) return _material;
                // Smithy 메뉴 6번이 만들어 두는 머티리얼 (빌드에 셰이더 포함 보장)
                Material fromResources = Resources.Load<Material>("SmithyParticle");
                if (fromResources != null) return _material = fromResources;
                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (s != null)
                {
                    _material = new Material(s) { name = "Smithy Particle (URP)" };
                    // 반투명(알파 블렌드)으로 설정 — 색상 페이드가 보이도록
                    _material.SetFloat("_Surface", 1f);
                    _material.SetFloat("_Blend", 0f);
                    _material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    _material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    _material.SetFloat("_ZWrite", 0f);
                    _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _material.renderQueue = (int)RenderQueue.Transparent;
                }
                else
                {
                    _material = new Material(Shader.Find("Sprites/Default")) { name = "Smithy Particle (Sprites)" };
                }
                return _material;
            }
        }

        /// <summary>재생하지 않은 상태의 템플릿 파티클을 만든다. GameFeelManager가 복제해서 쓴다.</summary>
        public static ParticleSystem Create(FeelParticle kind, Transform parent)
        {
            var go = new GameObject($"Particle_{kind}");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = DefaultMaterial;

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.03f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // 위로 뿜기

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;

            switch (kind)
            {
                case FeelParticle.Sparks:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.1f));
                    main.gravityModifier = 1.2f;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
                    col.color = Fade(new Color(1f, 0.9f, 0.5f), new Color(1f, 0.3f, 0.05f));
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.velocityScale = 0.04f;
                    renderer.lengthScale = 1f;
                    break;

                case FeelParticle.GreatBurst:
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius = 0.05f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5.5f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(1f, 0.7f, 0.2f));
                    main.gravityModifier = 0.6f;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });
                    col.color = Fade(Color.white, new Color(1f, 0.6f, 0.1f));
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.velocityScale = 0.05f;
                    renderer.lengthScale = 1.5f;
                    break;

                case FeelParticle.Smoke:
                    main.duration = 1f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
                    main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                    main.startColor = new Color(0.35f, 0.33f, 0.32f, 0.6f);
                    main.gravityModifier = -0.05f;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
                    col.color = Fade(new Color(0.5f, 0.48f, 0.45f), new Color(0.2f, 0.2f, 0.2f));
                    ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
                    size.enabled = true;
                    size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
                    renderer.renderMode = ParticleSystemRenderMode.Billboard;
                    break;

                case FeelParticle.Debris:
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius = 0.1f;
                    main.duration = 1.5f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
                    main.startSize3D = true;
                    main.startSizeX = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
                    main.startSizeY = new ParticleSystem.MinMaxCurve(0.008f, 0.015f);
                    main.startSizeZ = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
                    main.startRotation3D = true;
                    main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                    main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                    main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                    main.startColor = new Color(0.75f, 0.75f, 0.78f);
                    main.gravityModifier = 2f;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 30) });
                    col.color = Fade(Color.white, new Color(0.6f, 0.6f, 0.6f));
                    ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
                    rot.enabled = true;
                    rot.separateAxes = true;
                    rot.x = new ParticleSystem.MinMaxCurve(-8f, 8f);
                    rot.y = new ParticleSystem.MinMaxCurve(-8f, 8f);
                    rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
                    ParticleSystem.CollisionModule collision = ps.collision;
                    collision.enabled = true;
                    collision.type = ParticleSystemCollisionType.World;
                    collision.dampen = 0.4f;
                    collision.bounce = 0.3f;
                    renderer.renderMode = ParticleSystemRenderMode.Mesh;
                    renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    break;

                case FeelParticle.Frenzy:
                    shape.angle = 12f;
                    shape.radius = 0.15f;
                    main.duration = 0.8f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.35f, 0.1f), new Color(1f, 0.7f, 0.2f));
                    main.gravityModifier = -0.2f;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 50), new ParticleSystem.Burst(0.2f, 30) });
                    col.color = Fade(new Color(1f, 0.8f, 0.3f), new Color(0.8f, 0.1f, 0.05f));
                    renderer.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
            }
            return ps;
        }

        static ParticleSystem.MinMaxGradient Fade(Color start, Color end)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }
    }
}
