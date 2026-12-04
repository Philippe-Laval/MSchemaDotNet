namespace MSchemaDotNet.Types;

/// <summary>
/// Représente les informations d'une colonne dans une contrainte de clé étrangère.
/// </summary>
/// <param name="ColumnOrder">Position ordinale de la colonne dans la clé étrangère composite.</param>
/// <param name="SourceColumn">Nom de la colonne dans la table source contenant la clé étrangère.</param>
/// <param name="TargetColumn">Nom de la colonne référencée dans la table cible.</param>
public sealed record ForeignKeyColumnInfo(
    int ColumnOrder,
    string SourceColumn,
    string TargetColumn);

/// <summary>
/// Represents metadata about a database foreign key constraint.
/// </summary>
/// <param name="ForeignKeyName">Name of the foreign key constraint.</param>
/// <param name="SourceSchema">Schema of the table containing the foreign key.</param>
/// <param name="SourceTable">Table containing the foreign key.</param>
/// <param name="TargetSchema">Schema of the referenced table.</param>
/// <param name="TargetTable">Referenced table.</param>
/// <param name="DeleteAction">Referential action to perform on delete operations.</param>
/// <param name="UpdateAction">Referential action to perform on update operations.</param>
/// <param name="IsDisabled">Indicates whether the foreign key constraint is disabled.</param>
/// <param name="IsNotTrusted">Indicates whether the foreign key constraint is not trusted by the database engine.</param>
/// <param name="Columns">Column mappings that define the foreign key relationship.</param>
public sealed record ForeignKeyInfo(
    string ForeignKeyName,
    string SourceSchema,
    string SourceTable,
    string TargetSchema,
    string TargetTable,
    string DeleteAction,
    string UpdateAction,
    bool? IsDisabled,
    bool? IsNotTrusted,
    // For sqlite
    string? Match,
    IReadOnlyList<ForeignKeyColumnInfo> Columns);

// Used for internal processing of foreign key information, especially when dealing with multiple columns in composite foreign keys.
internal sealed record ForeignKeyRow(
    string ForeignKeyName,
    string SourceSchema,
    string SourceTable,
    string SourceColumn,
    string TargetSchema,
    string TargetTable,
    string TargetColumn,
    int ColumnOrder,
    string DeleteAction,
    string UpdateAction,
    bool? IsDisabled,
    bool? IsNotTrusted,
    // For sqlite
    string? Match);