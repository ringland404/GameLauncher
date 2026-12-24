using System.Runtime.InteropServices;

namespace GameLauncher.Library;

/// <summary>Reads another program's SQLite database with the reader that is part of Windows.</summary>
internal static class Sqlite
{
    private const int Ok = 0, Row = 100, Done = 101, ReadWrite = 2;

    /// <summary>
    /// Runs a query on a copy, so the original is never locked or changed, even while its own program is writing to it.
    /// </summary>
    /// <returns>Every value as text. Missing ones are empty.</returns>
    /// <exception cref="IOException">It is damaged, was copied halfway through a change, or looks different from what was expected.</exception>
    public static List<string[]> ReadCopy(string database, string query)
    {
        var copy = Path.Combine(Path.GetTempPath(), $"GameLauncher-{Guid.NewGuid():N}.db");
        try
        {
            Copy(database, copy);
            if (File.Exists(database + "-wal")) Copy(database + "-wal", copy + "-wal"); // The latest changes wait in here.
            return Read(copy, query);
        }
        finally
        {
            foreach (var file in new[] { copy, copy + "-wal", copy + "-shm" })
            {
                try { File.Delete(file); }
                catch (Exception e) when (Stores.IsReadError(e)) { }
            }
        }
    }

    private static void Copy(string from, string to)
    {
        using var source = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var target = File.Create(to);
        source.CopyTo(target);
    }

    private static List<string[]> Read(string file, string query)
    {
        nint database = 0, statement = 0;
        try
        {
            Check(sqlite3_open_v2(file, out database, ReadWrite, 0));
            Check(sqlite3_prepare16_v2(database, query, -1, out statement, 0));
            var rows = new List<string[]>();
            int result;
            while ((result = sqlite3_step(statement)) == Row)
            {
                var row = new string[sqlite3_column_count(statement)];
                for (var i = 0; i < row.Length; i++) row[i] = Marshal.PtrToStringUni(sqlite3_column_text16(statement, i)) ?? "";
                rows.Add(row);
            }
            if (result != Done) Check(result);
            return rows;
        }
        finally
        {
            sqlite3_finalize(statement);
            sqlite3_close(database);
        }
    }

    private static void Check(int result)
    {
        if (result != Ok) throw new IOException($"The list of games couldn't be read (code {result}). Try again in a moment.");
    }

    private const string Reader = "winsqlite3.dll";
    [DllImport(Reader)] private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string file, out nint database, int flags, nint system);
    [DllImport(Reader, CharSet = CharSet.Unicode)] private static extern int sqlite3_prepare16_v2(nint database, string query, int bytes, out nint statement, nint rest);
    [DllImport(Reader)] private static extern int sqlite3_step(nint statement);
    [DllImport(Reader)] private static extern int sqlite3_column_count(nint statement);
    [DllImport(Reader)] private static extern nint sqlite3_column_text16(nint statement, int column);
    [DllImport(Reader)] private static extern int sqlite3_finalize(nint statement);
    [DllImport(Reader)] private static extern int sqlite3_close(nint database);
}
