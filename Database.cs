using System;
using System.Data;
using System.Runtime.InteropServices;

// Small adapter for the SQLite library included in Windows.
class Database : IDisposable
{
    const string Library = "winsqlite3.dll";
    IntPtr db;
    [DllImport(Library, CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int sqlite3_open16(string path, out IntPtr db);
    [DllImport(Library, CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int length, out IntPtr statement, IntPtr tail);
    [DllImport(Library, CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int sqlite3_bind_text16(IntPtr statement, int index, string value, int bytes, IntPtr copy);
    [DllImport(Library)] static extern int sqlite3_step(IntPtr statement);
    [DllImport(Library)] static extern int sqlite3_column_count(IntPtr statement);
    [DllImport(Library)] static extern IntPtr sqlite3_column_name16(IntPtr statement,int index);
    [DllImport(Library)] static extern IntPtr sqlite3_column_text16(IntPtr statement,int index);
    [DllImport(Library)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
    [DllImport(Library)] static extern int sqlite3_finalize(IntPtr statement);
    [DllImport(Library)] static extern int sqlite3_close(IntPtr db);

    public Database(string path)
    {
        Check(sqlite3_open16(path,out db));
        Run("PRAGMA foreign_keys=ON");
        Run("PRAGMA busy_timeout=3000");
    }

    void Check(int code)
    {
        if(code != 0) throw new Exception(Marshal.PtrToStringUni(sqlite3_errmsg16(db)));
    }

    public DataTable Run(string sql, params object[] values)
    {
        IntPtr statement;
        Check(sqlite3_prepare16_v2(db,sql,-1,out statement,IntPtr.Zero));
        try
        {
            // Bind each question mark separately so input stays data.
            for(int i=0; i<values.Length; i++)
                Check(sqlite3_bind_text16(statement,i+1,values[i].ToString(),-1,new IntPtr(-1)));

            DataTable table = new DataTable();
            int count = sqlite3_column_count(statement);
            for(int i=0; i<count; i++)
                table.Columns.Add(Marshal.PtrToStringUni(sqlite3_column_name16(statement,i)));

            int result;
            while((result=sqlite3_step(statement)) == 100) // SQLITE_ROW
            {
                DataRow row = table.NewRow();
                for(int i=0; i<count; i++)
                    row[i] = Marshal.PtrToStringUni(sqlite3_column_text16(statement,i)) ?? "";
                table.Rows.Add(row);
            }
            if(result != 101) Check(result); // SQLITE_DONE
            return table;
        }
        finally { sqlite3_finalize(statement); }
    }

    public void Dispose() { sqlite3_close(db); }
}
