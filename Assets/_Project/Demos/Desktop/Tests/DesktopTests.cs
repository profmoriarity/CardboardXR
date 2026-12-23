using NUnit.Framework;

namespace CardboardXR.Demos.Desktop.Tests
{
    public class DesktopTests
    {
        [Test]
        public void TypedAddressesAndSearches()
        {
            Assert.AreEqual("https://example.com/a", WebActions.Address(" https://example.com/a ", ""));
            Assert.AreEqual("https://wikipedia.org", WebActions.Address("wikipedia.org", ""));
            Assert.AreEqual("https://www.google.com/search?q=cats%20and%20dogs", WebActions.Address("cats and dogs", "https://example.com"));
            Assert.AreEqual("https://www.youtube.com/results?search_query=lofi", WebActions.Address("lofi", "https://www.youtube.com/watch?v=x"));
            Assert.IsNull(WebActions.Address("  ", ""));
        }

        [Test]
        public void ALookAtThePageBecomesAPlaceOnIt()
        {
            var size = new UnityEngine.Vector2(800f, 450f);
            Assert.AreEqual(new UnityEngine.Vector2(0.5f, 0.5f), WebSurface.Unit(UnityEngine.Vector2.zero, size));
            Assert.AreEqual(new UnityEngine.Vector2(0f, 0f), WebSurface.Unit(new UnityEngine.Vector2(-400f, 225f), size));
            Assert.AreEqual(new UnityEngine.Vector2(1f, 1f), WebSurface.Unit(new UnityEngine.Vector2(900f, -900f), size));
        }

        [Test]
        public void QuotedTextCannotEndTheString()
        {
            Assert.AreEqual(@"'it\'s \\ \x3c/script>\n'", WebActions.Quote("it's \\ </script>\n"));
        }
    }
}
