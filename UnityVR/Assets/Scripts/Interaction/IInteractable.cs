namespace Museum.Preview
{
    /// <summary>
    /// 可交互物的最小契约。门、展柜、按钮都可以实现它，
    /// 这样玩家侧的交互射线只需要认识这个接口。
    /// </summary>
    public interface IInteractable
    {
        /// <summary>准星指到时显示的提示文案。</summary>
        string InteractionPrompt { get; }

        /// <summary>当前是否允许交互（动画中通常为 false）。</summary>
        bool CanInteract { get; }

        /// <summary>执行一次交互。</summary>
        void Interact();
    }
}
