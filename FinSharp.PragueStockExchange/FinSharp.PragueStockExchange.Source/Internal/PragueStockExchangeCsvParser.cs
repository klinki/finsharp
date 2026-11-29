using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TinyCsvParser;

namespace FinSharp.PragueStockExchange.Internal
{
    internal class PragueStockExchangeCsvParser
    {
		public PragueStockExchangeCsvParser()
        {

        }

        public IEnumerable<PragueStockExchangeCsvRow> GetDataFromFile(string filePath)
        {
            return CreateParser().ReadFromFile(filePath, Encoding.ASCII)
                .Select(row => row.Result)
                .ToList();
        }

        public List<PragueStockExchangeCsvRow> GetDataFromStream(Stream stream)
        {
            return CreateParser().ReadFromStream(stream, Encoding.ASCII)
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
