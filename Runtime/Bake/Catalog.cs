// The catalog of registered effects as Markdown (Documentation~/CATALOG.md), the C# stand-in for pixelfx's docs/CATALOG.md
// and tools/list.mjs: one table per category with each effect's id, description, tags, canvas, duration and whether it
// loops or performs an act. Search it with grep; CatalogTests keeps the file current.
// new in C#, not in pixelfx
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PixelFx
{
    public static class Catalog
    {
        public static string markdown()
        {
            var sb = new StringBuilder();
            var ids = FxRegistry.all.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
            sb.Append("# Effect catalog\n\n");
            sb.Append($"{ids.Count} effects, written by `Catalog.markdown()` from `FxRegistry` (CatalogTests fails when it is out of date: ");
            sb.Append("run the `WriteCatalog` test, or `bash Tools~/dotnet-test/run.sh --filter Name~WriteCatalog`). ");
            sb.Append("Search with `grep -i <word> Documentation~/CATALOG.md`; look with a contact sheet.\n");
            foreach (var cat in ids.GroupBy(id => id.Substring(0, id.IndexOf('/'))))
            {
                sb.Append($"\n## {cat.Key} ({cat.Count()})\n\n");
                sb.Append("| id | what | tags | canvas | s | |\n|---|---|---|---|---|---|\n");
                foreach (var id in cat)
                {
                    var e = FxRegistry.make(id);
                    var m = e.meta;
                    var kind = new List<string>();
                    if (m.loop) kind.Add("loop");
                    if (e.act != null) kind.Add("act");
                    if (m.actor > 0) kind.Add("actor");
                    sb.Append($"| `{id}` | {cell(m.desc)} | {cell(string.Join(", ", m.tags))} | {m.size[0]}x{m.size[1]} | {m.duration.ToString(CultureInfo.InvariantCulture)} | {string.Join(" ", kind)} |\n");
                }
            }
            return sb.ToString();
        }

        private static string cell(string s) => (s ?? "").Replace("|", "\\|").Replace("\n", " ");
    }
}
