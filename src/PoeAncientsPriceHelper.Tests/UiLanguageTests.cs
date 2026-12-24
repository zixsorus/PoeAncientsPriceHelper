using System.Windows;

namespace PoeAncientsPriceHelper.Tests;

public class UiLanguageTests
{
    [Fact]
    public void CompiledUiDictionariesHaveTheSameKeysAndValidPlaceholders()
    {
        // Load the same compiled dictionaries as the app without opening windows or starting hooks.
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                ResourceDictionary Load(string code) => (ResourceDictionary)System.Windows.Application.LoadComponent(
                    new Uri($"/PoeAncientsPriceHelper;component/Resources/Strings.{code}.xaml", UriKind.Relative));
                var en = Load("en");
                var th = Load("th");
                // A user can switch repeatedly. App brushes and third-party dictionaries must survive.
                var resources = new ResourceDictionary { ["CustomTheme"] = "custom" };
                resources.MergedDictionaries.Add(en);
                var language = new UiText(resources);
                language.Apply("th");
                language.Apply("th");
                Assert.Equal("กำหนดพื้นที่สแกน", resources["Calibrate"]);
                Assert.Equal(2, resources.MergedDictionaries.Count);
                language.Apply("en");
                Assert.Equal("Calibrate Region", resources["Calibrate"]);
                language.Apply("th");
                language.Apply("unsupported");
                Assert.Equal("Calibrate Region", resources["Calibrate"]);
                Assert.Single(resources.MergedDictionaries);
                Assert.Equal("custom", resources["CustomTheme"]);
                Assert.Equal("Calibrate the region to begin", en["ScanNeedRegion"]);
                Assert.Equal("กำหนดพื้นที่เพื่อเริ่มสแกน", th["ScanNeedRegion"]);
                Assert.Contains("กลับเข้าเกม", (string)th["ScanWaitGame"]);
                Assert.Contains("ภาษาไทย", (string)th["ScanThaiMissing"]);
                Assert.Equal("เริ่มสแกนอัตโนมัติ", th["AutoScan"]);
                Assert.Equal("หยุดสแกน", th["TrayStop"]);
                Assert.Equal("Start", en["ScanStartButton"]);
                Assert.Equal("ภาษาเมนู", th["UiLanguage"]);
                Assert.Equal(en.Keys.Cast<string>().Order(), th.Keys.Cast<string>().Order());
                foreach (string key in en.Keys)
                {
                    string original = Assert.IsType<string>(en[key]);
                    string translated = Assert.IsType<string>(th[key]);
                    Assert.False(string.IsNullOrWhiteSpace(translated), key);
                    var format = System.Text.CompositeFormat.Parse(original);
                    Assert.Equal(format.MinimumArgumentCount, System.Text.CompositeFormat.Parse(translated).MinimumArgumentCount);
                }
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
    }
}
