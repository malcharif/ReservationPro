using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ReservationPro.Models;

namespace ReservationPro.Matching
{
    /// Finds, for matched persons / passports / companies, the decision numbers they appear in
    /// (written into the matching file so the reviewer sees WHY a customer is flagged).
    public static class DecisionNumberLookup
    {
        public sealed class Info
        {
            public string Name { get; set; }
            public string Numbers { get; set; }
        }

        public class Row
        {
            public string Kind { get; set; }
            public int OriginalId { get; set; }
            public string Name { get; set; }
            public string Number { get; set; }
        }

        public static string Key(MatchHit h)
        {
            if (h.OriginalPersonId.HasValue) return "P" + h.OriginalPersonId.Value;
            if (h.OriginalPassportId.HasValue) return "S" + h.OriginalPassportId.Value;
            if (h.OriginalLegalPersonId.HasValue) return "L" + h.OriginalLegalPersonId.Value;
            return "";
        }

        public static async Task<Dictionary<string, Info>> FindAsync(DataDbContext db, List<int> personIds, List<int> passportIds, List<int> legalPersonIds, CancellationToken ct)
        {
            var result = new Dictionary<string, Info>(StringComparer.Ordinal);
            var rows = new List<Row>();
            // ids are integers produced by our own code: safe to inline. Chunked to keep statements small.
            foreach (var chunk in Chunk(personIds))
            {
                rows.AddRange(await db.Database.SqlQueryRaw<Row>(PersonSql("p.OriginalPersonId IN (" + string.Join(",", chunk) + ")", "'P'", "p.OriginalPersonId")).ToListAsync(ct));
            }
            foreach (var chunk in Chunk(passportIds))
            {
                rows.AddRange(await db.Database.SqlQueryRaw<Row>(PersonSql("p.PersonId IN (SELECT ps.PersonId FROM Passports ps WHERE ps.OriginalPassportId IN (" + string.Join(",", chunk) + "))", "'S'",
                    "(SELECT TOP 1 ps2.OriginalPassportId FROM Passports ps2 WHERE ps2.PersonId = p.PersonId AND ps2.OriginalPassportId IN (" + string.Join(",", chunk) + "))")).ToListAsync(ct));
            }
            foreach (var chunk in Chunk(legalPersonIds))
            {
                var sql = @"
SELECT 'L' AS Kind, lp.OriginalLegalPersonId AS OriginalId, lp.Name AS Name, CASE WHEN COALESCE(dt.ArabicName, mt.ArabicName) IS NULL THEN e.Number ELSE CONCAT(e.Number, ' (', RTRIM(LTRIM(COALESCE(dt.ArabicName, mt.ArabicName))), ')') END AS Number
FROM LegalPeople lp
JOIN PersonLegalPersons plp ON plp.LegalPersonId = lp.LegalPersonId
JOIN RequesterDetail rd ON rd.PersonLegalPersonId = plp.PersonLegalPersonId
JOIN DesisionSequesterDetailsElements el ON el.RequesterDetailId = rd.RequesterDetailId
JOIN provisionallySeizedEntities e ON e.ProvisionallySeizedEntityId = el.ProvisionallySeizedEntityId
LEFT JOIN DecisionType dt ON dt.DecisionTypeId = e.DecisionTypeId
LEFT JOIN MarkType mt ON mt.MarkTypeId = e.MarkTypeId
WHERE lp.OriginalLegalPersonId IN (" + string.Join(",", chunk) + ")";
                rows.AddRange(await db.Database.SqlQueryRaw<Row>(sql).ToListAsync(ct));
            }

            foreach (var g in rows.Where(r => r.OriginalId != 0).GroupBy(r => r.Kind + r.OriginalId))
            {
                result[g.Key] = new Info
                {
                    Name = g.Select(r => r.Name).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                    Numbers = string.Join(" ، ", g.Select(r => r.Number?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(30)),
                };
            }
            return result;
        }

        private static string PersonSql(string where, string kind, string originalIdExpr) => @"
SELECT " + kind + @" AS Kind, " + originalIdExpr + @" AS OriginalId, LTRIM(RTRIM(REPLACE(CONCAT(p.FirstName, ' ', p.FatherName, ' ', p.LastName), '  ', ' '))) AS Name, CASE WHEN COALESCE(dt.ArabicName, mt.ArabicName) IS NULL THEN e.Number ELSE CONCAT(e.Number, ' (', RTRIM(LTRIM(COALESCE(dt.ArabicName, mt.ArabicName))), ')') END AS Number
FROM Person p
JOIN RequesterDetail rd ON rd.PersonId = p.PersonId
JOIN DesisionSequesterDetailsElements el ON el.RequesterDetailId = rd.RequesterDetailId
JOIN provisionallySeizedEntities e ON e.ProvisionallySeizedEntityId = el.ProvisionallySeizedEntityId
LEFT JOIN DecisionType dt ON dt.DecisionTypeId = e.DecisionTypeId
LEFT JOIN MarkType mt ON mt.MarkTypeId = e.MarkTypeId
WHERE " + where + @"
UNION ALL
SELECT " + kind + @", " + originalIdExpr + @", LTRIM(RTRIM(REPLACE(CONCAT(p.FirstName, ' ', p.FatherName, ' ', p.LastName), '  ', ' '))), CASE WHEN COALESCE(dt.ArabicName, mt.ArabicName) IS NULL THEN e.Number ELSE CONCAT(e.Number, ' (', RTRIM(LTRIM(COALESCE(dt.ArabicName, mt.ArabicName))), ')') END
FROM Person p
JOIN PersonLegalPersons plp ON plp.PersonId = p.PersonId
JOIN RequesterDetail rd ON rd.PersonLegalPersonId = plp.PersonLegalPersonId
JOIN DesisionSequesterDetailsElements el ON el.RequesterDetailId = rd.RequesterDetailId
JOIN provisionallySeizedEntities e ON e.ProvisionallySeizedEntityId = el.ProvisionallySeizedEntityId
LEFT JOIN DecisionType dt ON dt.DecisionTypeId = e.DecisionTypeId
LEFT JOIN MarkType mt ON mt.MarkTypeId = e.MarkTypeId
WHERE " + where + @"
UNION ALL
SELECT " + kind + @", " + originalIdExpr + @", LTRIM(RTRIM(REPLACE(CONCAT(p.FirstName, ' ', p.FatherName, ' ', p.LastName), '  ', ' '))), CASE WHEN COALESCE(dt.ArabicName, mt.ArabicName) IS NULL THEN e.Number ELSE CONCAT(e.Number, ' (', RTRIM(LTRIM(COALESCE(dt.ArabicName, mt.ArabicName))), ')') END
FROM Person p
JOIN DeterminedMoneyPerson dmp ON dmp.PersonId = p.PersonId
JOIN RequesterDetail rd ON rd.DeterminedMoneyPersonId = dmp.DeterminedMoneyPersonId
JOIN DesisionSequesterDetailsElements el ON el.RequesterDetailId = rd.RequesterDetailId
JOIN provisionallySeizedEntities e ON e.ProvisionallySeizedEntityId = el.ProvisionallySeizedEntityId
LEFT JOIN DecisionType dt ON dt.DecisionTypeId = e.DecisionTypeId
LEFT JOIN MarkType mt ON mt.MarkTypeId = e.MarkTypeId
WHERE " + where;

        private static IEnumerable<List<int>> Chunk(List<int> ids)
        {
            for (var i = 0; i < ids.Count; i += 500)
            {
                yield return ids.GetRange(i, Math.Min(500, ids.Count - i));
            }
        }
    }
}
