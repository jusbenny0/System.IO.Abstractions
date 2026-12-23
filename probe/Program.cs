using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using System.Linq;

public static class Program
{
    static string Run(Func<IEnumerable<string>> f, string root)
    {
        try { return string.Join(",", f().Select(p => p.Substring(root.Length).TrimStart('/', '\\').Replace('\\', '/')).OrderBy(x => x, StringComparer.Ordinal)); }
        catch (Exception e) { return "!" + e.GetType().Name; }
    }

    public static void Main()
    {
        var root = Path.Combine(Path.GetTempPath(), "probe" + Guid.NewGuid().ToString("N"));
        var real = new FileSystem();
        var mock = new MockFileSystem();
        foreach (var fs in new IFileSystem[] { real, mock })
        {
            foreach (var d in new[] { "foo1", "bar", "bar/foo2", "dir.txt", "sub", "sub/foo3", "sub/deep", "sub/deep/foo4" }) fs.Directory.CreateDirectory(fs.Path.Combine(root, d));
            foreach (var f in new[] { "foo5.txt", "readme", "bar/foo6.txt", "sub/foo7", "a.b.txt" }) fs.File.WriteAllText(fs.Path.Combine(root, f), "x");
        }
        var methods = new Dictionary<string, Func<IFileSystem, string, EnumerationOptions, IEnumerable<string>>>
        {
            ["D.GetDirectories"] = (f, p, o) => f.Directory.GetDirectories(root, p, o),
            ["D.EnumerateDirectories"] = (f, p, o) => f.Directory.EnumerateDirectories(root, p, o),
            ["D.GetFiles"] = (f, p, o) => f.Directory.GetFiles(root, p, o),
            ["D.EnumerateFiles"] = (f, p, o) => f.Directory.EnumerateFiles(root, p, o),
            ["D.GetFileSystemEntries"] = (f, p, o) => f.Directory.GetFileSystemEntries(root, p, o),
            ["D.EnumerateFileSystemEntries"] = (f, p, o) => f.Directory.EnumerateFileSystemEntries(root, p, o),
            ["I.GetDirectories"] = (f, p, o) => f.DirectoryInfo.New(root).GetDirectories(p, o).Select(x => x.FullName),
            ["I.EnumerateDirectories"] = (f, p, o) => f.DirectoryInfo.New(root).EnumerateDirectories(p, o).Select(x => x.FullName),
            ["I.GetFiles"] = (f, p, o) => f.DirectoryInfo.New(root).GetFiles(p, o).Select(x => x.FullName),
            ["I.EnumerateFiles"] = (f, p, o) => f.DirectoryInfo.New(root).EnumerateFiles(p, o).Select(x => x.FullName),
            ["I.GetFileSystemInfos"] = (f, p, o) => f.DirectoryInfo.New(root).GetFileSystemInfos(p, o).Select(x => x.FullName),
            ["I.EnumerateFileSystemInfos"] = (f, p, o) => f.DirectoryInfo.New(root).EnumerateFileSystemInfos(p, o).Select(x => x.FullName),
        };
        var patterns = new[] { "*", "foo*", "FOO*", "*.txt", "*.*", "*.", ".", "", "foo?", "sub/foo*", "sub", "nomatch", "..", "../*", "a\0b", null };
        int same = 0, diff = 0;
        foreach (var m in methods)
        foreach (var p in patterns)
        foreach (var mt in new[] { MatchType.Simple, MatchType.Win32 })
        foreach (var rec in new[] { false, true })
        {
            var o = new EnumerationOptions { MatchType = mt, RecurseSubdirectories = rec };
            var r = Run(() => m.Value(real, p, o), root);
            var k = Run(() => m.Value(mock, p, o), root);
            if (r == k) { same++; Console.WriteLine($"OK|{m.Key}|{p?.Replace("\0", "\\0") ?? "null"}|{mt}|{rec}"); }
            else { diff++; Console.WriteLine($"DIFF|{m.Key}|{p?.Replace("\0", "\\0") ?? "null"}|{mt}|{rec}|real={r}|mock={k}"); }
        }
        var opts = new Dictionary<string, EnumerationOptions>
        {
            ["CaseSensitive"] = new() { MatchCasing = MatchCasing.CaseSensitive },
            ["SkipNone"] = new() { AttributesToSkip = 0 },
            ["Inaccessible"] = new() { IgnoreInaccessible = false },
            ["Special"] = new() { ReturnSpecialDirectories = true },
            ["MaxDepth0"] = new() { RecurseSubdirectories = true, MaxRecursionDepth = 0 },
            ["null"] = null,
        };
        foreach (var m in methods.Where(x => x.Key.Contains("Get")))
        foreach (var o in opts)
            Console.WriteLine($"OPT|{m.Key}|{o.Key}|real={Run(() => m.Value(real, "foo*", o.Value), root)}|mock={Run(() => m.Value(mock, "foo*", o.Value), root)}");
        Console.WriteLine($"SUM same={same} diff={diff}");
        real.Directory.Delete(root, true);
    }
}
