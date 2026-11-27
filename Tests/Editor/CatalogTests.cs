using System;
using System.IO;
using NUnit.Framework;
using static PixelFx.Tests.Fixture;

namespace PixelFx.Tests
{
    /// <summary>Documentation~/CATALOG.md lists every registered effect as Catalog.markdown() writes it.</summary>
    public class CatalogTests
    {
        private static string Path_ => Path.GetFullPath($"{PackageRoot}/Documentation~/CATALOG.md");

        [Test]
        public void CatalogIsCurrent()
        {
            Assert.That(File.Exists(Path_) ? File.ReadAllText(Path_).Replace("\r\n", "\n") : "", Is.EqualTo(Catalog.markdown()),
                "Documentation~/CATALOG.md is out of date: run the WriteCatalog test");
        }

        [Test, Explicit]
        public void WriteCatalog()
        {
            File.WriteAllText(Path_, Catalog.markdown());
            TestContext.WriteLine("wrote " + Path_);
        }
    }
}
