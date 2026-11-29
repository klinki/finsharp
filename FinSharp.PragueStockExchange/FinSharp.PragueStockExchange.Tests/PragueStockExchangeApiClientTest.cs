using FinSharp.PragueStockExchange;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PragueStockExchangeApiTest
{
    [TestClass]
    public class PragueStockExchangeApiClientTest
    {
        private static readonly DateTime Day = new DateTime(2025, 1, 2);
        private const string TopLevelUrl = "http://ftp.pse.cz/results.ak/pl250102.zip";
        private const string YearFolderUrl = "http://ftp.pse.cz/results.ak/2025/pl250102.zip";

        private const string CsvLine =
            "\"CZ0008040318\",\"MONETA MONEY BANK \",\"BAAGECBA\",\"2025/01/02\",80.50          ,.12      ,80.40          ,71.50          ,86.00          ,1190302      ,95658697.25        ,\"2025/01/02\",\"T\",\"2\",\"O\",80.20          ,80.50          ,80.25          ,1";

        [TestMethod]
        public async Task GetData_FileAtTopLevel_ReadsItWithoutTryingYearFolder()
        {
            var handler = new FakeHandler { [TopLevelUrl] = Zip("AK250102.csv", CsvLine) };

            var rows = (await CreateClient(handler).GetData(Day)).ToList();

            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual("CZ0008040318", rows[0].ISIN);
            Assert.AreEqual(80.50m, rows[0].Close);
            CollectionAssert.AreEqual(new[] { TopLevelUrl }, handler.Requests.ToArray());
        }

        [TestMethod]
        public async Task GetData_FileOnlyInYearFolder_ReadsItFromYearFolder()
        {
            var handler = new FakeHandler { [YearFolderUrl] = Zip("AK250102.csv", CsvLine) };

            var rows = (await CreateClient(handler).GetData(Day)).ToList();

            Assert.AreEqual(1, rows.Count);
            CollectionAssert.AreEqual(new[] { TopLevelUrl, YearFolderUrl }, handler.Requests.ToArray());
        }

        [TestMethod]
        public async Task GetData_FileInNeitherPlace_ThrowsDataNotFound()
        {
            var client = CreateClient(new FakeHandler());

            await Assert.ThrowsExactlyAsync<DataNotFoundException>(() => client.GetData(Day));
        }

        [TestMethod]
        public async Task GetData_ServerError_ThrowsDownloadErrorNotDataNotFound()
        {
            var handler = new FakeHandler { [TopLevelUrl] = HttpStatusCode.InternalServerError };

            var e = await Assert.ThrowsExactlyAsync<PragueStockExchangeException>(() => CreateClient(handler).GetData(Day));

            StringAssert.Contains(e.Message, "500");
            CollectionAssert.AreEqual(new[] { TopLevelUrl }, handler.Requests.ToArray());
        }

        [TestMethod]
        public async Task GetData_Timeout_ThrowsDownloadErrorNotDataNotFound()
        {
            var handler = new FakeHandler { Throw = new TaskCanceledException("timeout") };

            var e = await Assert.ThrowsExactlyAsync<PragueStockExchangeException>(() => CreateClient(handler).GetData(Day));

            StringAssert.Contains(e.Message, "timed out");
        }

        [TestMethod]
        public async Task GetData_ConnectionFails_ThrowsDownloadError()
        {
            var handler = new FakeHandler { Throw = new HttpRequestException("connection refused") };

            await Assert.ThrowsExactlyAsync<PragueStockExchangeException>(() => CreateClient(handler).GetData(Day));
        }

        [TestMethod]
        public async Task GetData_CancelledByCaller_ThrowsCancellation()
        {
            var handler = new FakeHandler { [TopLevelUrl] = Zip("AK250102.csv", CsvLine) };
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();

                await Assert.ThrowsAsync<OperationCanceledException>(() => CreateClient(handler).GetData(Day, cancellation.Token));
            }
        }

        [TestMethod]
        public async Task GetData_ArchiveWithoutPriceList_ThrowsReadError()
        {
            var handler = new FakeHandler { [TopLevelUrl] = Zip("BO250102.csv", CsvLine) };

            await Assert.ThrowsExactlyAsync<PragueStockExchangeException>(() => CreateClient(handler).GetData(Day));
        }

        [TestMethod]
        public async Task GetData_NotAZipFile_ThrowsReadError()
        {
            var handler = new FakeHandler { [TopLevelUrl] = Encoding.ASCII.GetBytes("<html>maintenance</html>") };

            await Assert.ThrowsExactlyAsync<PragueStockExchangeException>(() => CreateClient(handler).GetData(Day));
        }

        [TestMethod]
        public async Task GetData_SameDayConcurrently_EachCallReadsItsOwnDownload()
        {
            // The old client extracted every download to the same temp file and reused an existing one,
            // so parallel or repeated calls could read a stale or half-written file
            var handler = new FakeHandler { [TopLevelUrl] = Zip("AK250102.csv", CsvLine) };
            var client = CreateClient(handler);

            var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => client.GetData(Day)));

            Assert.IsTrue(results.All(rows => rows.Count() == 1));
        }

        [TestMethod]
        public async Task GetData_CzechNames_DecodesWindows1250()
        {
            const string line = "\"CZ0008019106\",\"KOMERČNÍ BANKA    \",\"BAAKOMB\",\"2025/01/02\",853.00         ,.53      ,848.50         ,780.00         ,880.00         ,105822       ,90268560.00        ,\"2025/01/02\",\"T\",\"2\",\"O\",847.00         ,855.00         ,850.00         ,1";
            var handler = new FakeHandler { [TopLevelUrl] = Zip("AK250102.csv", line) };

            var rows = (await CreateClient(handler).GetData(Day)).ToList();

            Assert.AreEqual("KOMERČNÍ BANKA", rows[0].Name);
        }

        private static readonly Encoding Windows1250 = CodePagesEncodingProvider.Instance.GetEncoding(1250);

        private static PragueStockExchangeApiClient CreateClient(FakeHandler handler)
        {
            return new PragueStockExchangeApiClient(new HttpClient(handler));
        }

        private static byte[] Zip(string entryName, string content)
        {
            using (var stream = new MemoryStream())
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                using (var writer = new StreamWriter(zip.CreateEntry(entryName).Open(), Windows1250))
                {
                    writer.Write(content);
                }

                return stream.ToArray();
            }
        }

        /// <summary>Answers each URL with a file or a status code, and 404 for anything else.</summary>
        private class FakeHandler : HttpMessageHandler, IEnumerable<KeyValuePair<string, object>>
        {
            private readonly Dictionary<string, object> _responses = new Dictionary<string, object>();

            public ConcurrentQueue<string> Requests { get; } = new ConcurrentQueue<string>();

            public Exception Throw { get; set; }

            public object this[string url]
            {
                set => _responses[url] = value;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string url = request.RequestUri.ToString();
                Requests.Enqueue(url);

                if (Throw != null)
                {
                    throw Throw;
                }

                if (!_responses.TryGetValue(url, out object response))
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
                }

                if (response is HttpStatusCode status)
                {
                    return Task.FromResult(new HttpResponseMessage(status));
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent((byte[])response) });
            }

            public IEnumerator<KeyValuePair<string, object>> GetEnumerator() => _responses.GetEnumerator();

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
