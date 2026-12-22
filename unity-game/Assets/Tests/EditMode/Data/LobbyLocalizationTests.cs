using System.IO;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Data
{
    public sealed class LobbyLocalizationTests
    {
        [Test]
        public void TurkishTableLoadsFromItsOwnRoot()
        {
            var service = new JsonLocalizationLoader(new LocalizationFileProvider(UnityEngine.Application.streamingAssetsPath));
            Assert.That(service.Get("gender_female"), Is.EqualTo("Kadın"));
            Assert.That(service.Get("ERR_CATALOG"), Does.Contain("kataloğu"));
            Assert.That(service.Get("unknown_key"), Is.EqualTo("unknown_key"));
        }

        [TestCase("../Cards/catalog_manifest.json")]
        [TestCase("/ui_tr.json")]
        [TestCase("C:/ui_tr.json")]
        [TestCase("sub/../ui_tr.json")]
        public void LocalizationProviderRejectsEscapingItsRoot(string path)
        {
            var files = new LocalizationFileProvider(UnityEngine.Application.streamingAssetsPath);
            Assert.Throws<InvalidDataException>(() => files.ReadAllBytes(path));
        }
    }
}
