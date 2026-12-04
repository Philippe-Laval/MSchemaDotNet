using MSchemaDotNet.Types;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MSchemaDotNet.Models
{
    public sealed class MSchema
    {
        private readonly DatabaseInfo _databaseInfo;
        private readonly IReadOnlyDictionary<string, IReadOnlyList<string>>? _tableColumns;
        private readonly Dictionary<string, Table> _tables;

        /// <summary>
        /// Initializes a new instance of the <see cref="MSchema"/> class 
        /// with the specified database information and optional table columns.
        /// </summary>
        /// <param name="databaseInfo">The database information.</param>
        /// <param name="tableColumns">A dictionary mapping table names to their columns.
        /// This allows to restrict the schema to only the specified tables and columns.
        /// When null, all tables and columns are included.</param>
        /// <exception cref="ArgumentNullException"></exception>
        public MSchema(DatabaseInfo databaseInfo,
                       IReadOnlyDictionary<string, IReadOnlyList<string>>? tableColumns = null)
        {
            _databaseInfo = databaseInfo ?? throw new ArgumentNullException(nameof(databaseInfo));
            _tableColumns = tableColumns;
            _tables = new Dictionary<string, Table>();

            if (_tableColumns == null)
            {
                // Initialize all tables
                foreach (var tableInfo in databaseInfo.Tables)
                {
                    _tables[tableInfo.Name] = new Table(tableInfo);
                }
            }
            else
            {
                // Initialize only specified tables
                var tableNames = _tableColumns.Keys;

                foreach (var tableInfo in databaseInfo.Tables)
                {
                    if (tableNames.Contains(tableInfo.Name))
                    {
                        _tables[tableInfo.Name] = new Table(tableInfo);
                    }
                }
            }
        }

        /// <summary>
        /// Returns a string representation of the database schema, including tables, columns, and foreign keys.
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();

            // Add database ID and name
            sb.AppendLine($"[DB_ID] {_databaseInfo.Name}");

            // Add Schema
            sb.AppendLine("[Schema]");

            foreach (var table in _tables.Values)
            {
                string tableName = table.Name;
                List<Column> columns = new List<Column>();

                sb.AppendLine($"# Table: {tableName}");

                // If no specific table columns are provided, include all columns
                if (_tableColumns == null)
                {
                    foreach (var columnInfo in table.Columns)
                    {
                        columns.Add(new Column(columnInfo));
                    }
                }
                else
                {
                    if (!_tableColumns.ContainsKey(tableName))
                    {
                        continue; // Skip tables not in the specified table columns
                    }
                    else
                    {
                        // Get the specified column names for the current table
                        var columnNames = _tableColumns[tableName];

                        // An empty list means include all columns for that table
                        if (columnNames.Count == 0)
                        {
                            foreach (var columnInfo in table.Columns)
                            {
                                columns.Add(new Column(columnInfo));
                            }
                        }
                        else
                        {
                            // Include only the specified columns for that table
                            foreach (var columnInfo in table.Columns)
                            {
                                if (columnNames.Contains(columnInfo.Name))
                                {
                                    columns.Add(new Column(columnInfo));
                                }
                            }
                        }
                    }
                }

                int count = columns.Count;
                if (count > 0)
                {
                    sb.AppendLine($"[");

                    int index = 0;
                    foreach (var column in columns)
                    {
                        bool isLast = (index == count - 1);

                        if (!isLast)
                        {
                            sb.AppendLine($"{column.ToString()},");
                        }
                        else
                        {
                            sb.AppendLine($"{column.ToString()}");
                        }

                        index++;
                    }

                    sb.AppendLine($"]");
                }
            }

            // Add Schema
            sb.AppendLine("[Foreign keys]");

            foreach (var table in _tables.Values)
            {
                foreach (var fk in table.ForeignKeys)
                {
                    foreach (var c in fk.Columns)
                    {
                        sb.AppendLine($"{fk.SourceTable}.{c.SourceColumn}={fk.TargetTable}.{c.TargetColumn}");
                        //sb.AppendLine($"{fk.SourceSchema}.{fk.SourceTable}.{c.SourceColumn}={fk.TargetSchema}.{fk.TargetTable}.{c.TargetColumn}");
                    }
                }
            }

            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// Creates a prompt for generating SQL based on the provided dialect, database schema, question, and evidence.
        /// </summary>
        /// <param name="dialect">The SQL dialect to use.</param>
        /// <param name="dbSchema">The database schema.</param>
        /// <param name="question">The question to answer.</param>
        /// <param name="evidence">The evidence to consider.</param>
        /// <param name="formatSqlOnOneLine">Whether to format the generated SQL on one line.</param>
        /// <returns>The generated prompt.</returns>
        public string CreatePrompt(string dialect, string dbSchema, string question, string? evidence, bool formatSqlOnOneLine = true)
        {
            StringBuilder sb = new StringBuilder();

            sb.AppendLine($"""
                You are now a {dialect} data analyst, and you are given a database schema as follows:

                {dbSchema}

                [Question]
                {question}
                """);

            if (!string.IsNullOrWhiteSpace(evidence))
            {
                sb.AppendLine();
                sb.AppendLine($"""
                [Evidence]
                {evidence}
                """);
            }

            // The generated SQL is protected by ```sql and ```.
            // gpt-6-luna will generate sql on multiple lines for easier readability.

            // The generated SQL must be on one line with white space normalized, and it is protected by ```sql and ```.
            // gpt-6-luna will generate sql on one line for easier comparison with the Gold SQL.

            if (formatSqlOnOneLine)
            {
                sb.AppendLine();
                sb.AppendLine($"""
                [Format]
                The generated SQL must be on one line with white space normalized, and it is protected by ```sql and ```.
                """);
            }
            else
            {
                sb.AppendLine();
                sb.AppendLine($"""  
                [Format]
                The generated SQL is protected by ```sql and ```.
                """);
            }

            if (!string.IsNullOrWhiteSpace(evidence))
            {
                sb.AppendLine();
                sb.AppendLine($"""
                Please read and understand the database schema carefully, and generate an executable SQL based on the user's question and evidence.
                """);
            }
            else
            {
                sb.AppendLine();
                sb.AppendLine($"""
                Please read and understand the database schema carefully, and generate an executable SQL based on the user's question.
                """);
            }

            string prompt = sb.ToString();

            return prompt;
        }
    }
}
