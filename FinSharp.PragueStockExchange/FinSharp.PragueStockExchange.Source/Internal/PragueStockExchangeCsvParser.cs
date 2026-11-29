using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TinyCsvParser;

namespace FinSharp.PragueStockExchange.Internal
{
    internal class PragueStockExchangeCsvParser
    {
        /// <summary>
        /// The exchange writes its CSV files in Windows-1250 (Central European), without a byte order mark.
        /// </summary>
        internal static readonly Encoding FileEncoding = CodePagesEncodingProvider.Instance.GetEncoding(1250);

		public PragueStockExchangeCsvParser()
        {

        }

        public IEnumerable<PragueStockExchangeCsvRow> GetDataFromFile(string filePath)
        {
            return CreateParser().ReadFromFile(filePath, FileEncoding)
                .Select(row => row.Result)
                .ToList();
        }

        public List<PragueStockExchangeCsvRow> GetDataFromStream(Stream stream)
        {
            return CreateParser().ReadFromStream(stream, FileEncoding)
                .Select(row => row.Result)
                .ToList();
        }

        private static CsvParser<PragueStockExchangeCsvRow> CreateParser()
        {
            CsvParserOptions options = new CsvParserOptions(false, ',');
            CsvParserMapping mapping = new CsvParserMapping();
            return new CsvParser<PragueStockExchangeCsvRow>(options, mapping);
        }
    }
}
