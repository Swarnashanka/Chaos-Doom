#nullable enable
using System;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Reads named command-line switches such as <c>-chaosMode host</c>. These
    /// let a headless dedicated server or a test harness select a role without
    /// rebuilding the content catalogs.
    /// </summary>
    public static class CommandLineOptions
    {
        public static string? Value(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;

            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) continue;

                if (i + 1 >= args.Length) return string.Empty;
                string next = args[i + 1];
                return next.StartsWith("-", StringComparison.Ordinal) ? string.Empty : next;
            }

            return null;
        }

        public static bool Has(string name) => Value(name) is not null;
    }
}
