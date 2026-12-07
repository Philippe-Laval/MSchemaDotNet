using MSchemaDotNet.Models;
using System;
using System.Collections.Generic;
using System.Text;

// MCS-SQL: Leveraging Multiple Prompts and Multiple-Choice Selection For Text-to-SQL Generation
// https://aclanthology.org/2025.coling-main.24.pdf

namespace MSchemaDotNet
{
    public static class SchemaLinkingPrompts
    {
        public const string PromptForTableLinking_ArticleExample = """
            ### Given a database schema, question, and knowledge evidence, 
            extract a list of tables that should be referenced to convert the question into SQL.
            
            ### SQLite SQL tables, with their properties:
            # molecule(molecule_id,label)
            # connected(atom_id,atom_id2,bond_id) 
            # bond(bond_id,molecule_id,bond_type) 
            # atom(atom_id,molecule_id,element) 
            #
            # atom.molecule_id=molecule.molecule_id 
            # bond.molecule_id=molecule.molecule_id 
            # connected.bond_id=bond.bond_id 
            # connected.atom_id2=atom.atom_id 
            # connected.atom_id=atom.atom_id 
            
            ### Question:
            Among all chemical compounds identified in the database, what percent of compounds form a triple-bond. 
            
            ### KnowledgeEvidence:
            triple bond refers to bond_type='#'; 
            
            You need to not only select the required tables, but also explain in detail why each table is needed.
            Your answer should strictly follow the following json format. 
            {
                "reasoning": "",
                "tables": []
            } 
            where "reasoning" is a string that explains the reasoning behind the selection of tables, 
            and "tables" is an array of strings representing the names of the selected tables.
            
            ### YourAnswer:
            """;

        public static string GetPromptForTableLinking(string databaseType, string schema, string question, List<string> knowledgeEvidences)
        {
            return $$"""
            ### Given a database schema, question, and knowledge evidence, 
            extract a list of tables that should be referenced to convert the question into SQL.
            
            ### {{databaseType}} SQL tables, with their properties:
            {{schema}}
            
            ### Question:
            {{question}}
            
            ### KnowledgeEvidence:
            {{string.Join("; ", knowledgeEvidences)}}
            
            You need to not only select the required tables, but also explain in detail why each table is needed.
            Your answer should strictly follow the following json format. 
            {
                "reasoning": "",
                "tables": []
            } 
            where "reasoning" is a string that explains the reasoning behind the selection of tables, 
            and "tables" is an array of strings representing the names of the selected tables.
            
            ### Your Answer:
            """;
        }   

        public const string PromptForColumnLinking_ArticleExample = """
            ### Given a database schema, question, and knowledge evidence, 
            extract a list of columns that should be referenced to convert the question into SQL.
            
            ### SQLite SQL tables, with their properties:
            # molecule(molecule_id,label) 
            # bond(bond_id,molecule_id,bond_type) 
            # 
            # bond.molecule_id=molecule.molecule_id 
            
            ### Question:
            Among all chemical compounds identified in the database, what percent of compounds form a triple-bond.
            
            ### Knowledge Evidence:
            triple bond refers to bond_type=’#’; 
            
            You need to not only select the required columns, 
            but also explain in detail why each column is needed.
            Your answer should strictly follow the following json format. 
            {
                "reasoning": "",
                "columns": ["table_name_i.column_name_j", ...],
            }
            where "reasoning" is a string that explains the reasoning behind the selection of columns,
            and "columns" is an array of strings representing the names of the selected columns in the format "table_name.column_name".
            
            ### YourAnswer:
            """;

        /// <summary>
        /// 
        /// </summary>
        /// <param name="databaseType"></param>
        /// <param name="schema">schema is limited to the tables identified during Table Linking.</param>
        /// <param name="question"></param>
        /// <param name="knowledgeEvidences"></param>
        /// <returns></returns>
        public static string GetPromptForColumnLinking(string databaseType, string schema, string question, List<string> knowledgeEvidences)
        {
            return $$"""
            ### Given a database schema, question, and knowledge evidence, 
            extract a list of columns that should be referenced to convert the question into SQL.
            
            ### {{databaseType}} SQL tables, with their properties:
            {{schema}}
            
            ### Question:
            {{question}}
            
            ### Knowledge Evidence:
            {{string.Join("; ", knowledgeEvidences)}}
            
            You need to not only select the required columns, but also explain in detail why each column is needed.
            Your answer should strictly follow the following json format. 
            {
                "reasoning": "",
                "columns": ["table_name_i.column_name_j", ...],
            }
            where "reasoning" is a string that explains the reasoning behind the selection of columns,
            and "columns" is an array of strings representing the names of the selected columns in the format "table_name.column_name".
            
            ### Your Answer:
            """;
        }

        public const string PromptforQuestionMasking_ArticleExample = """
            ### Given a DB schema and a question, mask the table name, column name, and values in the question.
            
            <example1>
            ### SQLite SQL tables, with their properties:
            # customers (CustomerID: integer, Segment: text, Currency: text )
            # gasstations (GasStationID: integer, ChainID: integer, Country: text, Segment: text ) 
            # products (ProductID: integer, Description: text ) 
            # transactions_1k (TransactionID: integer, Date: date, Time: text, CustomerID: integer, CardID: integer, GasStationID: integer, ProductID: integer, Amount: integer, Price: real ) 
            # yearmonth (CustomerID: integer, Date: text, Consumption: real ) 
            
            ### Question:
            For all the people who paid more than 29.00 per unit of product id No. 5. Give their consumption status in the August of 2012. 
            
            ### Masked Question:
            For all the [TABLE] who paid more than [VALUE] per unit of [COLUMN] [VALUE]. Give their consumption status in the [VALUE]. 
            </example1> 
            
            <example2>
            ### SQLite SQL tables, with their properties: 
            # customers ( CustomerID: integer, Segment: text, Currency: text ) 
            # gasstations (GasStationID: integer, ChainID: integer, Country: text, Segment: text ) 
            # products (ProductID: integer, Description: text ) 
            # transactions_1k (TransactionID: integer, Date: date, Time: text, CustomerID: integer, CardID: integer, GasStationID: integer, ProductID: integer, Amount: integer, Price: real ) 
            # yearmonth (CustomerID: integer, Date: text, Consumption: real ) 
            
            ### Question:
            How much did customer 6 consume in total between August and November 2013? 
            
            ### Masked Question:
            How much did [TABLE] [VALUE] consume in total between [VALUE] and [VALUE]? 
            </example2> 

            <example3> 
            ### SQLite SQL tables, with their properties: 
            # drivers ( driverId: integer, driverRef: text, number: integer, code: text, forename: text, surname: text, dob: date, nationality: text, url: text ) 
            
            ### Question:
            How many Australian drivers who were born in 1980? 
            
            ### Masked Question:
            How many [VALUE] [TABLE] who were born in [VALUE]? 
            </example3> 
            
            ### SQLite SQL tables, with their properties: 
            # molecule(molecule_id,label) 
            # bond(bond_id,molecule_id,bond_type) 
            # 
            # bond.molecule_id=molecule.molecule_id 

            ### Question:
            Among all chemical compounds identified in the database, what percent of compounds form a triple-bond. 
            
            ### Knowledge Evidence:
            triple bond refers to bond_type=’#’; 
            
            ### Masked Question:
            """;


        public static string GetExamplesForQuestionMasking(string databaseType)
        {
            return $$"""
            ### Given a DB schema and a question, mask the table name, column name, and values in the question.
            
            <example1>
            ### {{databaseType}} SQL tables, with their properties:
            # customers ( CustomerID: integer, Segment: text, Currency: text )
            # gasstations ( GasStationID: integer, ChainID: integer, Country: text, Segment: text ) 
            # products ( ProductID: integer, Description: text ) 
            # transactions_1k ( TransactionID: integer, Date: date, Time: text, CustomerID: integer, CardID: integer, GasStationID: integer, ProductID: integer, Amount: integer, Price: real ) 
            # yearmonth ( CustomerID: integer, Date: text, Consumption: real ) 
            
            ### Question:
            For all the people who paid more than 29.00 per unit of product id No. 5. Give their consumption status in the August of 2012. 
            
            ### Masked Question:
            For all the [TABLE] who paid more than [VALUE] per unit of [COLUMN] [VALUE]. Give their consumption status in the [VALUE]. 
            </example1> 
            
            <example2>
            ### {{databaseType}} SQL tables, with their properties: 
            # customers ( CustomerID: integer, Segment: text, Currency: text ) 
            # gasstations ( GasStationID: integer, ChainID: integer, Country: text, Segment: text ) 
            # products ( ProductID: integer, Description: text ) 
            # transactions_1k ( TransactionID: integer, Date: date, Time: text, CustomerID: integer, CardID: integer, GasStationID: integer, ProductID: integer, Amount: integer, Price: real ) 
            # yearmonth ( CustomerID: integer, Date: text, Consumption: real ) 
            
            ### Question:
            How much did customer 6 consume in total between August and November 2013? 
            
            ### Masked Question:
            How much did [TABLE] [VALUE] consume in total between [VALUE] and [VALUE]? 
            </example2> 

            <example3> 
            ### {{databaseType}} SQL tables, with their properties: 
            # drivers ( driverId: integer, driverRef: text, number: integer, code: text, forename: text, surname: text, dob: date, nationality: text, url: text ) 
            
            ### Question:
            How many Australian drivers who were born in 1980? 
            
            ### Masked Question:
            How many [VALUE] [TABLE] who were born in [VALUE]? 
            </example3> 
            """;
        }

        public static string GetPromptForQuestionMasking(string databaseType, string schema, string question, List<string> knowledgeEvidences)
        {
            return $$"""
            ### Given a DB schema and a question, mask the table name, column name, and values in the question.
            
            {{GetExamplesForQuestionMasking(databaseType)}} 
            

            ### {{databaseType}} SQL tables, with their properties: 
            {{schema}} 

            ### Question:
            {{question}} 
            
            ### Knowledge Evidence:
            {{string.Join("; ", knowledgeEvidences)}} 
            
            ### Masked Question:
            """;
        }

        public const string PromptForSQLGeneration_ArticleExample = """
            ### Given a database schema, question, and knowledge evidence, generate the correct sqlite SQL query for the question.
            
            <examples> 
            # Question: Among all the customers, what is the percentage of the customer’s nation being Germany? 
            # Knowledge Evidence: DIVIDE(COUNT(c_custkeywhenn_name=’GERMANY’),COUNT( c_custkey))aspercentage; 
            # Gold SQL: SELECTCAST(SUM(IIF(T2.n_name=’GERMANY’,1,0))ASREAL) * 100/COUNT (T1.c_custkey)FROMcustomerAS T1INNERJOINnationAST2ONT1.c_nationkey= T2.n_nationkey
            
            # Question: Among the schools whose donators are teachers, what is the percentage of schools that are in Brooklyn? 
            # Knowledge Evidence: donors are teachers refers to is_teacher_acct='t';Brooklyn isschool_city;percentage=Divide(Count(school_city-’Brooklyn’),Count( school_city))*100 
            # Gold SQL: SELECTCAST(SUM(CASEWHENT1.school_cityLIKE’Brooklyn’THEN1ELSE0 END)ASREAL) * 100/COUNT(T1.teacher_acctid)FROMprojectsAST1INNERJOIN donationsAST2ONT1.projectid =T2.projectidWHERET2.is_teacher_acct=’t’ 
            </examples> 
            
            ### SQLite SQL tables, with their properties: 
            # molecule(molecule_id,label) 
            # bond(bond_id,molecule_id,bond_type) 
            # 
            # bond.molecule_id=molecule.molecule_id 
            
            ### The type and description of each column: 
            # [molecule]
            - molecule_id(text): unique id of molecule
            - label(text): whether this molecule is carcinogenic or not 
            
            # [bond]
            - bond_id(text): unique id representing bonds
            - molecule_id(text): identifying the molecule in which the bond appears
            - bond_type(text): type of the bond
           
            ### Sample rows of each table in csv format: 
            #[molecule] 
            molecule_id,label 
            TR000,+ 
            TR001,+ 
            TR002,-
            
            #[bond] 
            bond_id,molecule_id,bond_type 
            TR000_1_2,TR000,- 
            TR000_2_3,TR000,- 
            TR000_2_4,TR000,- 
            
            ### Question: Among all chemical compounds identified in the database, what percent of compounds format a triple-bond.
            ### Knowledge Evidence: triple bond refers to bond_type='#'; 
            
            You need to not only create the SQL, but also provide the detailed reasoning steps required to create the SQL. 
            Your answer should strictly follow the following json format: 
            { 
                "reasoning": "",
                "sql": "",  
            }
            where "reasoning" is a string that explains the reasoning steps behind the generation of the SQL,
            and "sql" is a string representing the final generated SQL.

            ###YourAnswer:
            """;

        public static string GetPromptForSQLGeneration(string databaseType, string schema,
            string typeAndDescriptionForColumns, string rowsInCsvFormat,
            string question, List<string> knowledgeEvidences, 
            List<Example> examples)
        {
            return $$"""
            ### Given a database schema, question, and knowledge evidence, generate the correct sqlite SQL query for the question.
            
            <examples> 
            {{string.Join(Environment.NewLine, examples.Select(e => e.ToString()))}}
            </examples> 
            
            ### {{databaseType}} SQL tables, with their properties: 
            {{schema}} 
            
            ### The type and description of each column: 
            {{typeAndDescriptionForColumns}}
           
            ### Sample rows of each table in csv format: 
            {{rowsInCsvFormat}}
            

            ### Question: 
            {{question}}
            
            ### Knowledge Evidence: 
            {{string.Join("; ", knowledgeEvidences)}} 
            
            You need to not only create the SQL, but also provide the detailed reasoning steps required to create the SQL. 
            Your answer should strictly follow the following json format: 
            { 
                "reasoning": "",
                "sql": "",  
            }
            where "reasoning" is a string that explains the reasoning steps behind the generation of the SQL,
            and "sql" is a string representing the final generated SQL.

            ### Your Answer:
            """;
        }

        public const string PromptforSQLSelection_ArticleExample = """
            ### When a DB schema, a question, and a knowledge evidence are given, 
            and up to three SQLite queries expressing the question are given, 
            please choose the most accurate SQL based on the Checklist. 
            
            <examples> 
            # Question: Among all the customers, what is the percentage of the customer’s nation being Germany? 
            # Knowledge Evidence: DIVIDE(COUNT(c_custkey when n_name='GERMANY'),COUNT( c_custkey)) as percentage;
            # Gold SQL: SELECT CAST(SUM(IIF(T2.n_name='GERMANY', 1, 0)) AS REAL) * 100 / COUNT (T1.c_custkey) FROM customer AS T1 INNER JOIN nation AS T2 ON T1.c_nationkey= T2.n_nationkey 
            
            # Question: Among the schools whose donators are teachers, what is the percentage of schools that are in Brooklyn? 
            # Knowledge Evidence: donors are teachers refers to is_teacher_acct=’t’; Brooklyn is school_city; percentage = Divide(Count(school_city-'Brooklyn'),Count(school_city)) * 100 
            # Gold SQL: SELECT CAST(SUM(CASE WHEN T1.school_city LIKE 'Brooklyn' THEN 1 ELSE 0 END) ASREAL) * 100 / COUNT(T1.teacher_acctid) FROM projects AS T1 INNER JOIN donations AS T2 ON T1.projectid = T2.projectid WHERE T2.is_teacher_acct='t' 
            </examples>

            ### SQLite SQL tables, with their properties:
            # molecule(molecule_id,label) 
            # bond(bond_id,molecule_id,bond_type) 
            # 
            # bond.molecule_id=molecule.molecule_id 
            
            ### The type and description of each column: 
            # [molecule]
            - molecule_id(text): unique id of molecule
            - label(text): whether this molecule is carcinogenic or not 
            # [bond]
            - bond_id(text): unique id representing bonds
            - molecule_id(text): identifying the molecule in which the bond appears
            - bond_type(text): type of the bond
            
            ### Sample rows of each table in csv format:
            # [molecule] 
            molecule_id,label 
            TR000,+ 
            TR001,+ 
            TR002,-
            
            # [bond] 
            bond_id,molecule_id,bond_type 
            TR000_1_2,TR000,-
            TR000_2_3,TR000,-
            TR000_2_4,TR000,-
            
            ### Question: Among all chemical compounds identified in the database, what percent of compounds format a triple-bond.
            ### Knowledge Evidence: triple bond refers to bond_type='#'; 
            ### Candidate SQLs: 
            1. SELECT CAST(COUNT(CASE WHEN bond_type='#' THEN 1 ELSE NULL END) AS REAL) * 100 /COUNT(*) FROM bond
            2. SELECT CAST(COUNT(DISTINCT CASE WHEN bond_type='#' THEN molecule_id ELSE NULL END) AS REAL) * 100 / COUNT(DISTINCTmolecule_id) FROM bond 
            
            ### Checklist: 
            1. The SQL should accurately represent the question. 
            2. The SQL should accurately use the given knowledge evidence.
            3. The SELECT clause should not include any additional columns that are not included in the question. 
            4. The order of columns in the SELECT clause must be the same as the order in the question. 
            5. Check if the operations are being performed correctly according to the column type. 
            
            ### Instruction: 
            - If the first SQL satisfies all the conditions of the checklist, please choose the first SQL. If not, move on to the next SQL.
            - If there’s no SQL that satisfies all the requirements on the checklist, just choose the first SQL.
            - Provide a detailed step-by-step explanation following the order of the checklist when checking whether each SQL satisfies the checklist.
            - Your answer should strictly follow the following json format. 
            {
                "reasoning": "",
                "sql": ""
            } 
            where "reasoning" is a string that explains the reasoning steps behind the selection of the best SQL, 
            and "sql" is a string representing the final chosen SQL.

            ### Your Answer:
            """;

        public static string GetPromptforSQLSelection(string databaseType,
            string schema,
            string typeAndDescriptionForColumns, string rowsInCsvFormat,
            string question, List<string> knowledgeEvidences,
            List<Example> examples,
            List<string> candidateSQLs)
        {
            return $$"""
            ### When a DB schema, a question, and a knowledge evidence are given, 
            and up to three {{databaseType}} queries expressing the question are given, 
            please choose the most accurate SQL based on the Checklist. 
            
            <examples> 
            {{string.Join(Environment.NewLine, examples.Select(e => e.ToString()))}}
            </examples>

            ### {{databaseType}} SQL tables, with their properties:
            {{schema}} 
            
            ### The type and description of each column: 
            {{typeAndDescriptionForColumns}}
            
            ### Sample rows of each table in csv format:
            {{rowsInCsvFormat}}

            
            ### Question: 
            {{question}}
            
            ### Knowledge Evidence: 
            {{string.Join(";", knowledgeEvidences)}} 
            
            ### Candidate SQLs: 
            {{string.Join(Environment.NewLine, candidateSQLs)}}
            
            ### Checklist: 
            1. The SQL should accurately represent the question. 
            2. The SQL should accurately use the given knowledge evidence.
            3. The SELECT clause should not include any additional columns that are not included in the question. 
            4. The order of columns in the SELECT clause must be the same as the order in the question. 
            5. Check if the operations are being performed correctly according to the column type. 
            
            ### Instruction: 
            - If the first SQL satisfies all the conditions of the checklist, please choose the first SQL. If not, move on to the next SQL.
            - If there’s no SQL that satisfies all the requirements on the checklist, just choose the first SQL.
            - Provide a detailed step-by-step explanation following the order of the checklist when checking whether each SQL satisfies the checklist.
            - Your answer should strictly follow the following json format. 
            {
                "reasoning": "",
                "sql": ""
            } 
            where "reasoning" is a string that explains the reasoning steps behind the selection of the best SQL, 
            and "sql" is a string representing the final chosen SQL.

            ### Your Answer:
            """;
        }

    }
}
