using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Smithy
{
    /// <summary>
    /// 한글 TMP 폰트 공용 보관소. 모든 화면 글자와 3D 글자가 이 폰트를 쓴다.
    /// 우선순위:
    ///  1) ForgeHud의 Font 칸에 직접 넣은 폰트
    ///  2) Assets/Resources/Fonts/NanumGothic.ttf로 실행할 때 자동으로 만든 동적(Dynamic) TMP 폰트
    ///  3) TMP 기본 폰트 (한글 없음 → 네모로 나옴)
    /// 나눔고딕은 SIL Open Font License 1.1이라 게임에 포함해 배포할 수 있다 (같은 폴더의 라이선스 파일 참고).
    /// </summary>
    public static class UIFont
    {
        const string FallbackTtf = "Fonts/NanumGothic";

        static TMP_FontAsset _font;
        static TMP_FontAsset _runtime;
        static bool _triedRuntime;
        static bool _ttfMissing;

        public static TMP_FontAsset Font
        {
            get
            {
                if (_font != null) return _font;
                TMP_FontAsset runtime = RuntimeKoreanFont();
                return runtime != null ? runtime : TMP_Settings.defaultFontAsset;
            }
            set => _font = value;
        }

        public static void ApplyTo(TMP_Text text)
        {
            TMP_FontAsset f = Font;
            if (text != null && f != null) text.font = f;
        }

        /// <summary>
        /// 나눔고딕으로 동적 TMP 폰트를 만든다 (한 번만). 쓰이는 글자만 그때그때 아틀라스에 그려 넣는다.
        /// TMP 기본 폰트의 대체(fallback) 목록에도 넣어서, 폰트를 따로 지정하지 않은 글자도 한글이 나오게 한다.
        /// </summary>
        static TMP_FontAsset RuntimeKoreanFont()
        {
            // 플레이를 다시 시작하면 이전에 만든 폰트는 파괴되므로, 살아 있을 때만 재사용한다.
            if (_runtime != null) return _runtime;
            if (_triedRuntime && _ttfMissing) return null;
            _triedRuntime = true;

            Font ttf = Resources.Load<Font>(FallbackTtf);
            if (ttf == null)
            {
                _ttfMissing = true;
                Debug.LogWarning("[Smithy] 한글 폰트를 찾지 못했습니다 (Resources/Fonts/NanumGothic.ttf). 한글이 네모로 나올 수 있습니다.");
                return null;
            }

            _runtime = TMP_FontAsset.CreateFontAsset(ttf, 48, 6, GlyphRenderMode.SDFAA, 2048, 2048,
                AtlasPopulationMode.Dynamic, true);
            if (_runtime == null) return null;
            _runtime.name = "NanumGothic (Runtime SDF)";

            if (TMP_Settings.fallbackFontAssets != null)
            {
                TMP_Settings.fallbackFontAssets.RemoveAll(f => f == null); // 지난 플레이에서 파괴된 것 정리
                TMP_Settings.fallbackFontAssets.Add(_runtime);
            }
            return _runtime;
        }
    }
}
