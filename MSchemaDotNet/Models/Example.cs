using System;
using System.Collections.Generic;
using System.Text;

namespace MSchemaDotNet.Models
{
    public class Example
    {
        public string Question { get; init; }
        public List<string> KnowledgeEvidences { get; init; }
        public string GoldSQL { get; init; }

        public Example(string question, List<string> knowledgeEvidences, string goldSQL)
        {
            Question = question;
            KnowledgeEvidences = knowledgeEvidences;
            GoldSQL = goldSQL;
        }

        public override string ToString()
        {  
            // # Question: Among all the customers, what is the percentage of the customer’s nation being Germany? 
            // # Knowledge Evidence: DIVIDE(COUNT(c_custkey when n_name='GERMANY'), COUNT(c_custkey)) as percentage; 
            // # Gold SQL: SELECT CAST(SUM(IIF(T2.n_name='GERMANY',1,0)) AS REAL) * 100 / COUNT(T1.c_custkey) FROM customer AS T1 INNER JOIN nation AS T2 ON T1.c_nationkey= T2.n_nationkey
     
            return $"# Question: {Question}\n# Knowledge Evidence: {string.Join("; ", KnowledgeEvidences)}\n# Gold SQL: {GoldSQL}";
        }
    }
}
