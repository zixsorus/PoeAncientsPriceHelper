using System.Windows;
using Application = System.Windows.Application;

namespace PoeAncientsPriceHelper;

// UI thread only. English stays installed as the fallback for missing or unknown translations.
// Never use the game language here: that choice only controls item recognition.
internal sealed class UiText(ResourceDictionary resources)
{
    private ResourceDictionary? _thai;

    internal void Apply(string? language)
    {
        var dictionaries = resources.MergedDictionaries;
        if (language == "th")
        {
            _thai ??= (ResourceDictionary)Application.LoadComponent(
                new Uri("/PoeAncientsPriceHelper;component/Resources/Strings.th.xaml", UriKind.Relative));
            if (!dictionaries.Contains(_thai)) dictionaries.Add(_thai);
        }
        else if (_thai is not null)
        {
            dictionaries.Remove(_thai);
        }
    }

    internal static string Get(string key) => (string)Application.Current.FindResource(key);
    internal static string Format(string key, params object[] args) => string.Format(Get(key), args);
}
