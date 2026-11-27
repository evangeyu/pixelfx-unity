using System.Collections.Generic;
using NUnit.Framework;

namespace PixelFx.Tests
{
    /// <summary>Every ported effect passes the checker (check.mjs passes them all in JS). Warnings are printed, not failed.</summary>
#if PIXELFX_DOTNET_TESTS
    [Parallelizable(ParallelScope.All)]
#endif
    public class CheckTests
    {
        public static IEnumerable<string> Ids() => FxRegistry.all.Keys;

        [TestCaseSource(nameof(Ids))]
        public void Passes(string id)
        {
            var rep = Check.run(id, FxRegistry.all[id], PixelFx.Editor.FxTools.sourceOf(FxRegistry.make(id).GetType()));
            if (rep.notes.Count > 0) TestContext.WriteLine(rep.ToString());
            Assert.That(rep.errors, Is.Empty, rep.ToString());
        }

        [Test]
        public void ContactSheetRenders()
        {
            var img = Preview.contactSheet("impacts/hit-spark", FxRegistry.all["impacts/hit-spark"]);
            Assert.That(img.w, Is.GreaterThan(136));
            Assert.That(img.h, Is.GreaterThan(80));
        }
    }
}
