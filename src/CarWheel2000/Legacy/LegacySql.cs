using Microsoft.Data.Sqlite;

namespace CarWheel2000.Legacy;

public static class LegacySql
{
    public static int Run(LegacyDatabase db, string sql, params (string Name, object? Value)[] args)
    {
        using var cn = db.Open();
        using var cmd = Build(cn, sql, args);
        return cmd.ExecuteNonQuery();
    }

    public static object? One(LegacyDatabase db, string sql, params (string Name, object? Value)[] args)
    {
        using var cn = db.Open();
        using var cmd = Build(cn, sql, args);
        return cmd.ExecuteScalar();
    }

    public static List<LegacyDataBag> Rows(LegacyDatabase db, string sql, params (string Name, object? Value)[] args)
    {
        var rows = new List<LegacyDataBag>();
        using var cn = db.Open();
        using var cmd = Build(cn, sql, args);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var bag = new LegacyDataBag();
            for (var i = 0; i < reader.FieldCount; i++) bag[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(bag);
        }
        return rows;
    }

    private static SqliteCommand Build(SqliteConnection connection, string sql, params (string Name, object? Value)[] args)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var arg in args) command.Parameters.AddWithValue(arg.Name, arg.Value ?? DBNull.Value);
        return command;
    }
}
