using System;

namespace WinWithWords.Skillz
{
    /// <summary>
    /// Decoupled bootstrap registry allowing the real Skillz SDK adapter (in Assembly-CSharp,
    /// where Assets/Skillz compiles) to register itself without coupling Gameplay, UI, or App
    /// assemblies directly to Skillz SDK concrete types.
    /// </summary>
    public static class SkillzServiceRegistry
    {
        private static Func<ISkillzService> _realProviderFactory;

        public static bool HasRealProvider => _realProviderFactory != null;

        public static void RegisterRealProviderFactory(Func<ISkillzService> factory)
        {
            _realProviderFactory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        public static bool TryCreateRealService(out ISkillzService service)
        {
            if (_realProviderFactory == null)
            {
                service = null;
                return false;
            }

            service = _realProviderFactory();
            return service != null;
        }
    }
}
