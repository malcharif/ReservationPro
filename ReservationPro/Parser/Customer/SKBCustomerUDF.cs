using System.Collections;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Data.SqlTypes;
/*
using FuzzySharp;

// MAC
//using Microsoft.SqlServer.Server;

// WINDOWS
using Microsoft.Data.SqlClient.Server;

namespace SKBReservationSQLCLR
{
    public class SKBFuzzySearchUtils
    {
        /// <summary>
        /// Performs Fuzzy Match between two strings
        /// 
        /// NOTES:
        /// - `in` is used for performance reasons https://devblogs.microsoft.com/premier-developer/the-in-modifier-and-the-readonly-structs-in-c/
        /// </summary>
        /// 
        /// <param name="input1"></param>
        /// First SqlString to compare
        /// <param name="input2"></param>
        /// Second SqlString to compare
        /// <param name="threshold"></param>
        /// Fuzzy Threshold [0-100]
        /// <param name="isPartialRatio"></param>
        /// Indicates usage if PartialRatio or not
        ///
        /// <returns>SqlBoolean indicating successful or failed fuzzy-match</returns>
        public static SqlBoolean DoFuzzyMatch(in SqlString input1, in SqlString input2, in SqlInt16 threshold, in bool isPartialRatio)
        {
            // Check null's
            if (input1.IsNull || input2.IsNull || threshold.IsNull) return SqlBoolean.False;

            // Check if invalid input
            if (input1.Value.Length <= 2 || input2.Value.Length <= 2) return SqlBoolean.False;

            // Cheap matching
            // NOTE: `.Value` for `==` is unnecessary https://docs.microsoft.com/en-us/dotnet/api/system.data.sqltypes.sqlstring.op_equality
            if (input1 == input2) return SqlBoolean.True;

            // Fuzzy matching
            if (isPartialRatio)
            {
                // PartialRatio
                if (Fuzz.PartialRatio(input1.Value, input2.Value, FuzzySharp.PreProcess.PreprocessMode.None) > threshold.Value) return SqlBoolean.True;
            }
            else
            {
                // Ratio
                if (Fuzz.Ratio(input1.Value, input2.Value, FuzzySharp.PreProcess.PreprocessMode.None) > threshold.Value) return SqlBoolean.True;
            }


            // No match
            return SqlBoolean.False;
        }
    } // class SKBFuzzySearchUtils

    public class SKBFuzzySearchClass
    {
        /// SKBCustomerChecker Scalar User-Defined Functions (UDF)
        /// Used in SQL Server (SQLCLR)
        /// Should be only used for fuzzy matching (fuzzywuzzy) -- comparing customers names with people names in ProvisionallySeizedEntities
        ///
        /// These SqlFunction attributes are defined like this to hopefully allow more optimization/indexing/parallelization by SQL Server engine. Attributes source: https://docs.microsoft.com/en-us/dotnet/api/microsoft.sqlserver.server.sqlfunctionattribute?view=dotnet-plat-ext-5.0
        /// 
        /// Reference: https://docs.microsoft.com/en-us/sql/relational-databases/clr-integration-database-objects-user-defined-functions/clr-scalar-valued-functions?view=sql-server-2016
        [SqlFunction(DataAccess = DataAccessKind.None, SystemDataAccess = SystemDataAccessKind.None, IsDeterministic = true, IsPrecise = true)]
        public static SqlBoolean SKBFuzzySearchPartialRatio(SqlString input1, SqlString input2, SqlInt16 threshold)
        {
            return SKBFuzzySearchUtils.DoFuzzyMatch(input1: input1, input2: input2, threshold: threshold, isPartialRatio: true);
        }

        /// SKBCustomerChecker Scalar User-Defined Functions (UDF)
        /// Used in SQL Server (SQLCLR)
        /// Should be only used for fuzzy matching (fuzzywuzzy) -- comparing customers names with people names in ProvisionallySeizedEntities
        ///
        /// These SqlFunction attributes are defined like this to hopefully allow more optimization/indexing/parallelization by SQL Server engine. Attributes source: https://docs.microsoft.com/en-us/dotnet/api/microsoft.sqlserver.server.sqlfunctionattribute?view=dotnet-plat-ext-5.0
        /// 
        /// Reference: https://docs.microsoft.com/en-us/sql/relational-databases/clr-integration-database-objects-user-defined-functions/clr-scalar-valued-functions?view=sql-server-2016
        [SqlFunction(DataAccess = DataAccessKind.None, SystemDataAccess = SystemDataAccessKind.None, IsDeterministic = true, IsPrecise = true)]
        public static SqlBoolean SKBFuzzySearchRatio(SqlString input1, SqlString input2, SqlInt16 threshold)
        {
            return SKBFuzzySearchUtils.DoFuzzyMatch(input1: input1, input2: input2, threshold: threshold, isPartialRatio: false);
        }
    } // class SKBFuzzySearchClass

} // namespace
*/
