using System;
using System.Collections.Generic;

namespace WinWithWords.UI
{
    public enum AppScreenId
    {
        Splash = 0,
        MainMenu = 1,
        HowToPlay = 2,
        Settings = 3,
        MockLobby = 4,
        Versus = 5,
        Gameplay = 6,
        Results = 7
    }

    /// <summary>
    /// Pure C# screen navigation stack for clean back-button handling across Main Menu, Settings, and How to Play.
    /// </summary>
    public sealed class AppNavigationHistory
    {
        private readonly Stack<AppScreenId> _backStack = new Stack<AppScreenId>();

        public AppScreenId CurrentScreen { get; private set; }
        public int BackStackCount => _backStack.Count;

        public event Action<AppScreenId, AppScreenId> ScreenChanged;

        public AppNavigationHistory(AppScreenId initialScreen = AppScreenId.Splash)
        {
            CurrentScreen = initialScreen;
        }

        public void NavigateTo(AppScreenId nextScreen, bool pushCurrentToBackStack = false)
        {
            if (nextScreen == CurrentScreen)
                return;

            AppScreenId previous = CurrentScreen;
            if (pushCurrentToBackStack)
                _backStack.Push(previous);

            CurrentScreen = nextScreen;
            ScreenChanged?.Invoke(previous, nextScreen);
        }

        public void ResetToRoot(AppScreenId rootScreen)
        {
            _backStack.Clear();
            AppScreenId previous = CurrentScreen;
            CurrentScreen = rootScreen;
            if (previous != rootScreen)
                ScreenChanged?.Invoke(previous, rootScreen);
        }

        public bool TryGoBack(out AppScreenId targetScreen)
        {
            if (_backStack.Count == 0)
            {
                targetScreen = CurrentScreen;
                return false;
            }

            AppScreenId previous = CurrentScreen;
            targetScreen = _backStack.Pop();
            CurrentScreen = targetScreen;
            ScreenChanged?.Invoke(previous, targetScreen);
            return true;
        }
    }
}
