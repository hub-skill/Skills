using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace ProjetoApi.Testes;

/// <summary>
/// Banco falso para os testes rodarem sem servidor: registra o SQL e os valores enviados. Registre nas fábricas de
/// teste no lugar do <see cref="DbDataSource"/> real.
/// </summary>
public sealed class FonteFalsa : DbDataSource
{
    private readonly List<(string Sql, object?[] Valores)> _comandos = [];

    public IReadOnlyList<(string Sql, object?[] Valores)> Comandos => _comandos;

    public int Commits { get; private set; }

    public override string ConnectionString => "falso";

    protected override DbConnection CreateDbConnection() => new ConexaoFalsa(this);

    private void Anotar(string sql, DbParameterCollection parametros) =>
        _comandos.Add((sql, [.. parametros.Cast<DbParameter>().Select(p => p.Value)]));

    private sealed class ConexaoFalsa(FonteFalsa fonte) : DbConnection
    {
        private ConnectionState _estado;

        [AllowNull]
        public override string ConnectionString { get; set; } = "falso";

        public override string Database => "falso";

        public override string DataSource => "falso";

        public override string ServerVersion => "0";

        public override ConnectionState State => _estado;

        public override bool CanCreateBatch => true;

        public override void ChangeDatabase(string databaseName)
        {
        }

        public override void Open() => _estado = ConnectionState.Open;

        public override void Close() => _estado = ConnectionState.Closed;

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => new TransacaoFalsa(this, fonte);

        protected override DbCommand CreateDbCommand() => new ComandoFalso(fonte) { Connection = this };

        protected override DbBatch CreateDbBatch() => new LoteFalso(fonte) { Connection = this };
    }

    private sealed class TransacaoFalsa(DbConnection conexao, FonteFalsa fonte) : DbTransaction
    {
        public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;

        protected override DbConnection DbConnection => conexao;

        public override void Commit() => fonte.Commits++;

        public override void Rollback()
        {
        }
    }

    private sealed class ComandoFalso(FonteFalsa fonte) : DbCommand
    {
        private readonly ParametrosFalsos _parametros = new();

        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;

        public override int CommandTimeout { get; set; }

        public override CommandType CommandType { get; set; }

        public override bool DesignTimeVisible { get; set; }

        public override UpdateRowSource UpdatedRowSource { get; set; }

        protected override DbConnection? DbConnection { get; set; }

        protected override DbParameterCollection DbParameterCollection => _parametros;

        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel()
        {
        }

        public override void Prepare()
        {
        }

        public override int ExecuteNonQuery()
        {
            fonte.Anotar(CommandText, _parametros);
            return 1;
        }

        public override object? ExecuteScalar()
        {
            fonte.Anotar(CommandText, _parametros);
            return 1;
        }

        protected override DbParameter CreateDbParameter() => new ParametroFalso();

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
    }

    private sealed class LoteFalso(FonteFalsa fonte) : DbBatch
    {
        private readonly ComandosDoLote _comandos = new();

        public override int Timeout { get; set; }

        protected override DbBatchCommandCollection DbBatchCommands => _comandos;

        protected override DbConnection? DbConnection { get; set; }

        protected override DbTransaction? DbTransaction { get; set; }

        public override int ExecuteNonQuery()
        {
            foreach (var comando in _comandos)
            {
                fonte.Anotar(comando.CommandText, comando.Parameters);
            }

            return _comandos.Count;
        }

        public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(ExecuteNonQuery());

        public override object? ExecuteScalar() => ExecuteNonQuery();

        public override Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(ExecuteScalar());

        public override void Prepare()
        {
        }

        public override Task PrepareAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public override void Cancel()
        {
        }

        protected override DbBatchCommand CreateDbBatchCommand() => new ComandoDoLote();

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();

        protected override Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class ComandoDoLote : DbBatchCommand
    {
        private readonly ParametrosFalsos _parametros = new();

        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;

        public override CommandType CommandType { get; set; }

        public override int RecordsAffected => 1;

        public override bool CanCreateParameter => true;

        protected override DbParameterCollection DbParameterCollection => _parametros;

        public override DbParameter CreateParameter() => new ParametroFalso();
    }

    private sealed class ComandosDoLote : DbBatchCommandCollection
    {
        private readonly List<DbBatchCommand> _itens = [];

        public override int Count => _itens.Count;

        public override bool IsReadOnly => false;

        public override void Add(DbBatchCommand item) => _itens.Add(item);

        public override void Clear() => _itens.Clear();

        public override bool Contains(DbBatchCommand item) => _itens.Contains(item);

        public override void CopyTo(DbBatchCommand[] array, int arrayIndex) => _itens.CopyTo(array, arrayIndex);

        public override IEnumerator<DbBatchCommand> GetEnumerator() => _itens.GetEnumerator();

        public override int IndexOf(DbBatchCommand item) => _itens.IndexOf(item);

        public override void Insert(int index, DbBatchCommand item) => _itens.Insert(index, item);

        public override bool Remove(DbBatchCommand item) => _itens.Remove(item);

        public override void RemoveAt(int index) => _itens.RemoveAt(index);

        protected override DbBatchCommand GetBatchCommand(int index) => _itens[index];

        protected override void SetBatchCommand(int index, DbBatchCommand batchCommand) => _itens[index] = batchCommand;
    }

    private sealed class ParametroFalso : DbParameter
    {
        public override DbType DbType { get; set; }

        public override ParameterDirection Direction { get; set; }

        public override bool IsNullable { get; set; }

        [AllowNull]
        public override string ParameterName { get; set; } = string.Empty;

        public override int Size { get; set; }

        [AllowNull]
        public override string SourceColumn { get; set; } = string.Empty;

        public override bool SourceColumnNullMapping { get; set; }

        public override object? Value { get; set; }

        public override void ResetDbType()
        {
        }
    }

    private sealed class ParametrosFalsos : DbParameterCollection
    {
        private readonly List<DbParameter> _itens = [];

        public override int Count => _itens.Count;

        public override object SyncRoot => _itens;

        public override int Add(object value)
        {
            _itens.Add((DbParameter)value);
            return _itens.Count - 1;
        }

        public override void AddRange(Array values)
        {
            foreach (var valor in values)
            {
                Add(valor!);
            }
        }

        public override void Clear() => _itens.Clear();

        public override bool Contains(object value) => _itens.Contains((DbParameter)value);

        public override bool Contains(string value) => IndexOf(value) >= 0;

        public override void CopyTo(Array array, int index) => ((ICollection)_itens).CopyTo(array, index);

        public override IEnumerator GetEnumerator() => _itens.GetEnumerator();

        public override int IndexOf(object value) => _itens.IndexOf((DbParameter)value);

        public override int IndexOf(string parameterName) => _itens.FindIndex(p => p.ParameterName == parameterName);

        public override void Insert(int index, object value) => _itens.Insert(index, (DbParameter)value);

        public override void Remove(object value) => _itens.Remove((DbParameter)value);

        public override void RemoveAt(int index) => _itens.RemoveAt(index);

        public override void RemoveAt(string parameterName) => _itens.RemoveAt(IndexOf(parameterName));

        protected override DbParameter GetParameter(int index) => _itens[index];

        protected override DbParameter GetParameter(string parameterName) => _itens[IndexOf(parameterName)];

        protected override void SetParameter(int index, DbParameter value) => _itens[index] = value;

        protected override void SetParameter(string parameterName, DbParameter value) => _itens[IndexOf(parameterName)] = value;
    }
}
