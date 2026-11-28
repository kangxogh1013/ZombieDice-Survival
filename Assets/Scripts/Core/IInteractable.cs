namespace ZombieDice
{
    /// <summary>
    /// [E] 키로 상호작용 가능한 대상 (아이템, 상자, 문, 상점, 작업대)
    /// </summary>
    public interface IInteractable
    {
        // 화면 중앙에 표시할 안내 문구. null 이면 표시 안 함
        string GetPrompt(PlayerContext ctx);
        void Interact(PlayerContext ctx);
    }
}
