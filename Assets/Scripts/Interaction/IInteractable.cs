namespace Smithy
{
    public enum InteractionKind
    {
        Click,      // 좌클릭 (홀드를 지원하지 않는 대상)
        HoldStart,  // 좌클릭 누름 (홀드 지원 대상)
        HoldEnd,    // 좌클릭 뗌, 또는 홀드 중 커서가 대상을 벗어남
        Secondary   // 우클릭
    }

    /// <summary>클릭할 수 있는 3D 오브젝트. 콜라이더가 있는 오브젝트나 그 부모에 붙인다.</summary>
    public interface IInteractable
    {
        /// <summary>이 작업 구역 뷰에서만 반응한다.</summary>
        ViewId View { get; }

        /// <summary>true면 좌클릭이 Click 대신 HoldStart / HoldEnd로 들어온다.</summary>
        bool SupportsHold { get; }

        /// <summary>false면 호버 표시는 하되 좌클릭을 무시한다 (우클릭은 항상 전달).</summary>
        bool CanInteract(PlayerInteraction player);

        /// <summary>커서 옆에 띄울 안내 문구.</summary>
        string GetPrompt(PlayerInteraction player);

        void OnHoverEnter();
        void OnHoverExit();
        void Interact(PlayerInteraction player, InteractionKind kind);
    }
}
