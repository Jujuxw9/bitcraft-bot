namespace BitcraftBot.Server.Protocol;

// Copie locale des lignes reçues, table par table. Le serveur envoie d'abord tout (abonnement),
// puis seulement les changements (suppressions puis ajouts ; une modification = les deux).
public sealed class TableCache
{
    private readonly object _lock = new();
    private Dictionary<string, Dictionary<string, Row>> _tables = new(StringComparer.Ordinal);

    public void Clear()
    {
        lock (_lock)
        {
            _tables = new(StringComparer.Ordinal);
        }
    }

    public void Apply(TableChange change)
    {
        lock (_lock)
        {
            ApplyTo(_tables, change);
        }
    }

    private static void ApplyTo(Dictionary<string, Dictionary<string, Row>> tables, TableChange change)
    {
        if (!tables.TryGetValue(change.Table, out var rows))
        {
            rows = new Dictionary<string, Row>(StringComparer.Ordinal);
            tables[change.Table] = rows;
        }
        foreach (var row in change.Deletes)
        {
            rows.Remove(row.Key);
        }
        foreach (var row in change.Inserts)
        {
            rows[row.Key] = row;
        }
    }

    // Remplace tout le contenu (réponse complète à un nouvel abonnement).
    // Le nouvel état est construit à part, puis échangé d'un coup : un lecteur voit l'ancien ou le nouveau,
    // jamais un cache vide ou à moitié rempli (avant, un instantané pris entre les deux effaçait les ressources connues).
    public void Reset(IEnumerable<TableChange> changes)
    {
        var fresh = new Dictionary<string, Dictionary<string, Row>>(StringComparer.Ordinal);
        foreach (var change in changes)
        {
            ApplyTo(fresh, change);
        }
        lock (_lock)
        {
            _tables = fresh;
        }
    }

    public IReadOnlyList<Row> Rows(string table)
    {
        lock (_lock)
        {
            return _tables.TryGetValue(table, out var rows) ? rows.Values.ToList() : [];
        }
    }

    public IReadOnlyDictionary<string, int> Counts()
    {
        lock (_lock)
        {
            return _tables.ToDictionary(t => t.Key, t => t.Value.Count);
        }
    }
}

public sealed record TableChange(string Table, IReadOnlyList<Row> Inserts, IReadOnlyList<Row> Deletes);
