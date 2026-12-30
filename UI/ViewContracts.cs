namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Implemented by child views and panels that refresh colors/brushes on theme switch.
    /// </summary>
    public interface IThemeableView
    {
        void ApplyTheme();
    }

    /// <summary>
    /// Implemented by child views and panels that refresh typography and localized labels.
    /// </summary>
    public interface ILocalizableView
    {
        void ApplyLocalization();
    }
}
