using System.Collections.Generic;

namespace DarkFantasy.UI
{
    public interface IUiWindow
    {
        void SetWindowFocus(bool focused);
        void HandleBack();
        void CloseWindow();
    }

    public sealed class UiWindowStack
    {
        private readonly List<IUiWindow> windows = new List<IUiWindow>();
        public int Count => windows.Count;
        public IUiWindow Top => windows.Count == 0 ? null : windows[windows.Count - 1];
        public bool Contains(IUiWindow window) => windows.Contains(window);

        public void Push(IUiWindow window)
        {
            if (window == null || ReferenceEquals(Top, window)) return;
            var previous = Top;
            windows.Remove(window);
            windows.Add(window);
            previous?.SetWindowFocus(false);
            window.SetWindowFocus(true);
        }

        public bool Remove(IUiWindow window)
        {
            bool wasTop = ReferenceEquals(Top, window);
            if (!windows.Remove(window)) return false;
            if (wasTop)
            {
                window.SetWindowFocus(false);
                Top?.SetWindowFocus(true);
            }
            return true;
        }

        public IUiWindow[] Clear()
        {
            var removed = windows.ToArray();
            var previous = Top;
            windows.Clear();
            previous?.SetWindowFocus(false);
            return removed;
        }
    }
}
