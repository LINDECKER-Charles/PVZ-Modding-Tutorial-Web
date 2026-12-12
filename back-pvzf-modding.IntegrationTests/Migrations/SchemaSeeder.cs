using System.Text.RegularExpressions;
using Npgsql;
using NpgsqlTypes;

namespace BoilerplateJWT.IntegrationTests.Migrations;

/// <summary>
/// Remplit CHAQUE table du schéma courant de la base (quel qu'il soit : celui de la release
/// précédente, pas celui du code) par introspection du catalogue : colonnes, types, nullabilité,
/// clés étrangères. Ainsi la montée de version est éprouvée sur des tables non vides — là où
/// cassent une colonne NOT NULL sans défaut, un index unique, une FK ou une conversion de type —
/// sans script de données à réécrire à chaque release.
/// </summary>
/// <remarks>
/// Ligne 0 obligatoire pour toute table (échec explicite sinon) ; les suivantes sont au mieux.
/// Les CHECK métier (paire ordonnée, cible unique, valeur ±1…) sont satisfaits par repli :
/// entiers à 1, puis clés étrangères facultatives réduites à la première, puis à aucune. Une
/// colonne texte bornée par un CHECK d'énumération (<c>col IN ('a', 'b')</c>) reçoit une valeur
/// permise, lue dans le catalogue.
/// </remarks>
internal sealed partial class SchemaSeeder(NpgsqlConnection connection)
{
    public const int RowsPerTable = 3;

    private static readonly DateTime Epoch = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // Violations « attendues » d'une variante de ligne : on tente la suivante.
    private static readonly HashSet<string> RetryableStates =
        [PostgresErrorCodes.CheckViolation, PostgresErrorCodes.UniqueViolation, PostgresErrorCodes.NotNullViolation];

    private sealed record Column(string Name, string Udt, bool Nullable, int? MaxLength, string? Allowed = null);

    private sealed record ForeignKey(string Name, string Table, string[] Columns, string RefTable, string[] RefColumns, bool Nullable);

    public List<string> Log { get; } = [];

    /// <summary>Amorce toutes les tables puis renvoie le nombre de lignes de chacune.</summary>
    public async Task<IReadOnlyDictionary<string, long>> SeedAllTablesAsync()
    {
        Dictionary<string, List<Column>> columns = await ReadColumnsAsync();
        List<ForeignKey> foreignKeys = await ReadForeignKeysAsync(columns);

        foreach (string table in InsertionOrder(columns.Keys, foreignKeys))
            await SeedTableAsync(table, columns[table], foreignKeys.Where(fk => fk.Table == table).ToList());

        return await CountRowsAsync(connection, columns.Keys);
    }

    public static async Task<IReadOnlyDictionary<string, long>> CountRowsAsync(NpgsqlConnection connection, IEnumerable<string> tables)
    {
        Dictionary<string, long> counts = [];
        foreach (string table in tables)
        {
            await using NpgsqlCommand count = new($"SELECT count(*) FROM \"{table}\"", connection);
            counts[table] = (long)(await count.ExecuteScalarAsync())!;
        }
        return counts;
    }

    public static async Task<HashSet<string>> ReadTablesAsync(NpgsqlConnection connection)
    {
        HashSet<string> tables = [];
        await using NpgsqlCommand command = new("""
            SELECT table_name FROM information_schema.tables
            WHERE table_schema = 'public' AND table_type = 'BASE TABLE' AND table_name <> '__EFMigrationsHistory'
            """, connection);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            tables.Add(reader.GetString(0));
        return tables;
    }

    private async Task<Dictionary<string, List<Column>>> ReadColumnsAsync()
    {
        HashSet<string> tables = await ReadTablesAsync(connection);
        Dictionary<string, List<Column>> columns = tables.ToDictionary(t => t, _ => new List<Column>());

        // Identités et colonnes générées : valeurs posées par le serveur, jamais par nous.
        await using NpgsqlCommand command = new("""
            SELECT table_name, column_name, udt_name, is_nullable = 'YES', character_maximum_length
            FROM information_schema.columns
            WHERE table_schema = 'public' AND is_identity = 'NO' AND is_generated = 'NEVER'
            ORDER BY table_name, ordinal_position
            """, connection);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (columns.TryGetValue(reader.GetString(0), out List<Column>? list))
                list.Add(new Column(reader.GetString(1), reader.GetString(2), reader.GetBoolean(3),
                    reader.IsDBNull(4) ? null : reader.GetInt32(4)));
        }
        await reader.CloseAsync();

        Dictionary<(string Table, string Column), string> allowed = await ReadEnumeratedValuesAsync();
        foreach ((string table, List<Column> list) in columns)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (allowed.TryGetValue((table, list[i].Name), out string? value))
                    list[i] = list[i] with { Allowed = value };
            }
        }
        return columns;
    }

    /// <summary>
    /// Première valeur permise par les CHECK d'énumération de chaque colonne, que Postgres
    /// restitue sous la forme <c>col = ANY (ARRAY['a'::text, …])</c> ; intersection quand
    /// plusieurs CHECK bornent la même colonne.
    /// </summary>
    private async Task<Dictionary<(string Table, string Column), string>> ReadEnumeratedValuesAsync()
    {
        Dictionary<(string Table, string Column), List<string>> sets = [];
        await using NpgsqlCommand command = new("""
            SELECT t.relname, pg_get_constraintdef(c.oid)
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            WHERE c.contype = 'c' AND c.connamespace = 'public'::regnamespace
            """, connection);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            string table = reader.GetString(0);
            foreach (Match match in EnumerationCheck().Matches(reader.GetString(1)))
            {
                List<string> values = ArrayLiteral().Matches(match.Groups["array"].Value)
                    .Select(v => v.Groups["value"].Value.Replace("''", "'"))
                    .ToList();
                (string, string) key = (table, match.Groups["column"].Value);
                sets[key] = sets.TryGetValue(key, out List<string>? previous)
                    ? previous.Intersect(values).ToList()
                    : values;
            }
        }

        return sets.Where(s => s.Value.Count > 0).ToDictionary(s => s.Key, s => s.Value[0]);
    }

    [GeneratedRegex(@"\(*""?(?<column>\w+)""?\)*(?:::[a-z ]+)?\s*=\s*ANY\s*\(+(?<array>ARRAY\[[^\]]*\])")]
    private static partial Regex EnumerationCheck();

    [GeneratedRegex(@"'(?<value>(?:[^']|'')*)'")]
    private static partial Regex ArrayLiteral();

    private async Task<List<ForeignKey>> ReadForeignKeysAsync(Dictionary<string, List<Column>> columns)
    {
        List<ForeignKey> foreignKeys = [];
        await using NpgsqlCommand command = new("""
            SELECT c.conname, t.relname, rt.relname,
                   array_agg(a.attname ORDER BY k.ord), array_agg(ra.attname ORDER BY k.ord)
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            JOIN pg_class rt ON rt.oid = c.confrelid
            CROSS JOIN LATERAL unnest(c.conkey, c.confkey) WITH ORDINALITY AS k(att, refatt, ord)
            JOIN pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = k.att
            JOIN pg_attribute ra ON ra.attrelid = c.confrelid AND ra.attnum = k.refatt
            WHERE c.contype = 'f' AND c.connamespace = 'public'::regnamespace
            GROUP BY c.conname, t.relname, rt.relname
            ORDER BY t.relname, c.conname
            """, connection);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            string table = reader.GetString(1);
            string[] fkColumns = reader.GetFieldValue<string[]>(3);
            bool nullable = columns.TryGetValue(table, out List<Column>? cols)
                && fkColumns.All(name => cols.Any(c => c.Name == name && c.Nullable));
            foreignKeys.Add(new ForeignKey(reader.GetString(0), table, fkColumns, reader.GetString(2),
                reader.GetFieldValue<string[]>(4), nullable));
        }
        return foreignKeys;
    }

    /// <summary>
    /// Tri topologique : parents d'abord, FK facultatives comprises (une ligne enfant peut alors
    /// pointer un parent) ; un cycle n'est rompu que par une FK facultative, laissée à NULL.
    /// </summary>
    private static List<string> InsertionOrder(IEnumerable<string> tables, List<ForeignKey> foreignKeys)
    {
        HashSet<string> remaining = tables.ToHashSet();
        IEnumerable<string> Parents(string table, bool requiredOnly) => foreignKeys
            .Where(fk => fk.Table == table && fk.RefTable != table && (!requiredOnly || !fk.Nullable))
            .Select(fk => fk.RefTable);

        List<string> order = [];
        while (remaining.Count > 0)
        {
            List<string> ready = remaining.Where(t => Parents(t, requiredOnly: false).All(order.Contains)).Order().ToList();
            if (ready.Count == 0)
                ready = remaining.Where(t => Parents(t, requiredOnly: true).All(order.Contains)).Order().Take(1).ToList();
            if (ready.Count == 0)
                throw new InvalidOperationException(
                    $"Cycle de clés étrangères obligatoires entre : {string.Join(", ", remaining)}");
            order.AddRange(ready);
            remaining.ExceptWith(ready);
        }
        return order;
    }

    private async Task SeedTableAsync(string table, List<Column> columns, List<ForeignKey> foreignKeys)
    {
        Dictionary<string, List<object[]>> parents = [];
        foreach (ForeignKey fk in foreignKeys)
            parents[fk.Name] = await ReadParentKeysAsync(fk);

        for (int row = 0; row < RowsPerTable; row++)
        {
            PostgresException? last = null;
            bool inserted = false;
            for (int variant = 0; variant < 4 && !inserted; variant++)
            {
                // Une FK sur la table elle-même voit les lignes déjà posées.
                foreach (ForeignKey fk in foreignKeys.Where(fk => fk.RefTable == table))
                    parents[fk.Name] = await ReadParentKeysAsync(fk);

                try
                {
                    inserted = await InsertRowAsync(table, columns, foreignKeys, parents, row, variant);
                }
                catch (PostgresException ex) when (RetryableStates.Contains(ex.SqlState))
                {
                    last = ex;
                }
            }

            if (!inserted && row == 0)
                throw new InvalidOperationException(
                    $"Impossible d'amorcer la table {table} : {last?.MessageText ?? "clé étrangère obligatoire sans parent"}", last);
            if (!inserted)
                Log.Add($"{table} : ligne {row} ignorée ({last?.SqlState})");
        }
    }

    private async Task<bool> InsertRowAsync(
        string table, List<Column> columns, List<ForeignKey> foreignKeys,
        Dictionary<string, List<object[]>> parents, int row, int variant)
    {
        Dictionary<string, object?> values = [];
        int optionalSeen = 0;
        for (int k = 0; k < foreignKeys.Count; k++)
        {
            ForeignKey fk = foreignKeys[k];
            List<object[]> candidates = parents[fk.Name];
            // Variante 2 : seule la première FK facultative qui a un parent est renseignée.
            bool keep = !fk.Nullable || variant <= 1 || (variant == 2 && optionalSeen == 0);
            if (fk.Nullable && candidates.Count > 0)
                optionalSeen++;

            if (!keep || candidates.Count == 0)
            {
                if (!fk.Nullable)
                    return false;
                foreach (string name in fk.Columns)
                    values[name] = DBNull.Value;
                continue;
            }

            object[] parent = candidates[(row + k) % candidates.Count];
            for (int i = 0; i < fk.Columns.Length; i++)
                values[fk.Columns[i]] = parent[i];
        }

        List<NpgsqlParameter> parameters = [];
        foreach (Column column in columns)
        {
            NpgsqlParameter parameter = values.TryGetValue(column.Name, out object? fkValue)
                ? new NpgsqlParameter { Value = fkValue }
                : ValueFor(table, column, row, variant);
            parameter.ParameterName = $"p{parameters.Count}";
            parameters.Add(parameter);
        }

        string sql = columns.Count == 0
            ? $"INSERT INTO \"{table}\" DEFAULT VALUES"
            : $"INSERT INTO \"{table}\" ({string.Join(", ", columns.Select(c => $"\"{c.Name}\""))}) " +
              $"VALUES ({string.Join(", ", parameters.Select(p => "@" + p.ParameterName))})";
        await using NpgsqlCommand insert = new(sql, connection);
        insert.Parameters.AddRange(parameters.ToArray());
        await insert.ExecuteNonQueryAsync();
        return true;
    }

    private async Task<List<object[]>> ReadParentKeysAsync(ForeignKey fk)
    {
        string keys = string.Join(", ", fk.RefColumns.Select(c => $"\"{c}\""));
        await using NpgsqlCommand command = new(
            $"SELECT {keys} FROM \"{fk.RefTable}\" ORDER BY {keys} LIMIT {RowsPerTable}", connection);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        List<object[]> rows = [];
        while (await reader.ReadAsync())
        {
            object[] values = new object[reader.FieldCount];
            reader.GetValues(values);
            rows.Add(values);
        }
        return rows;
    }

    private static NpgsqlParameter ValueFor(string table, Column column, int row, int variant)
    {
        int number = variant == 0 ? row + 1 : 1;
        string text = Truncate($"s{row}", column.MaxLength);
        return column.Udt switch
        {
            "int2" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Smallint, Value = (short)number },
            "int4" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Integer, Value = number },
            "int8" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = (long)number },
            "numeric" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Numeric, Value = (decimal)number },
            "float4" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Real, Value = (float)number },
            "float8" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Double, Value = (double)number },
            "bool" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Boolean, Value = false },
            "varchar" or "text" or "bpchar" or "citext" => new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Text,
                Value = column.Allowed ?? text,
            },
            "uuid" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = Guid.NewGuid() },
            "timestamptz" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = Epoch.AddDays(row) },
            "timestamp" => new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Timestamp,
                Value = DateTime.SpecifyKind(Epoch.AddDays(row), DateTimeKind.Unspecified),
            },
            "date" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Date, Value = DateOnly.FromDateTime(Epoch).AddDays(row) },
            "interval" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Interval, Value = TimeSpan.FromHours(1) },
            "jsonb" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Jsonb, Value = "{}" },
            "json" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Json, Value = "{}" },
            "bytea" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bytea, Value = new byte[] { 0 } },
            "_text" or "_varchar" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Text, Value = Array.Empty<string>() },
            "_int4" => new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Integer, Value = Array.Empty<int>() },
            _ => throw new NotSupportedException(
                $"Type {column.Udt} ({table}.{column.Name}) inconnu de SchemaSeeder : lui ajouter une valeur."),
        };
    }

    private static string Truncate(string value, int? maxLength) =>
        maxLength is int max && value.Length > max ? value[..max] : value;
}
