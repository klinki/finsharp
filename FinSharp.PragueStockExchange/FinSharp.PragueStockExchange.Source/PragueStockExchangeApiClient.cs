using FinSharp.PragueStockExchange.Internal;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace FinSharp.PragueStockExchange
{
    public class PragueStockExchangeApiClient
    {
        private static readonly HttpClient SharedHttpClient = new HttpClient();

        private readonly HttpClient _httpClient;
        private readonly PragueStockExchangeCsvParser _parser;

        const string API_URL = "http://ftp.pse.cz/results.ak";
        const string ZIP_FILE_NAME = "pl{DATE}.zip";
        const string RESULT_FILE_NAME = "AK{DATE}.csv";
        const string DATE_FORMAT = "yyMMdd";
        const int MIN_YEAR = 2013;

        internal PragueStockExchangeApiClient(HttpClient httpClient, PragueStockExchangeCsvParser parser)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _parser = parser;
        }

        public PragueStockExchangeApiClient(HttpClient httpClient) : this(httpClient, new PragueStockExchangeCsvParser())
        { }

        public PragueStockExchangeApiClient() : this(SharedHttpClient)
        { }

        /// <summary>
        /// Downloads the exchange's price list (AK file) of one trading day.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The date is in the future, before 2013 or on a weekend.</exception>
        /// <exception cref="DataNotFoundException">The exchange has no results file for the day (a holiday, or not published yet).</exception>
        /// <exception cref="PragueStockExchangeException">The download failed (timeout, server error) or the file could not be read.</exception>
        public Task<IEnumerable<PragueStockExchangeCsvRow>> GetData(DateTime date)
        {
            return GetData(date, CancellationToken.None);
        }

        /// <inheritdoc cref="GetData(DateTime)"/>
        public async Task<IEnumerable<PragueStockExchangeCsvRow>> GetData(DateTime date, CancellationToken cancellationToken)
        {
            ValidateDate(date);

            foreach (string url in GetFileUrls(date))
            {
                byte[] archive = await DownloadArchive(url, cancellationToken).ConfigureAwait(false);

                if (archive != null)
                {
                    return ReadArchive(archive, date, url);
                }
            }

            throw new DataNotFoundException($"No results file for {date:yyyy-MM-dd}");
        }

        /// <summary>
        /// Where the results file of the day can be. The exchange keeps the latest days at the top of
        /// results.ak and moves finished years into a results.ak/YYYY folder by hand, at no fixed time
        /// (2024 in January 2025, 2025 not yet in November 2026), so both places are tried.
        /// </summary>
        protected IEnumerable<string> GetFileUrls(DateTime date)
        {
            string fileName = ZIP_FILE_NAME.Replace("{DATE}", date.ToString(DATE_FORMAT));

            yield return $"{API_URL}/{fileName}";
            yield return $"{API_URL}/{date.Year}/{fileName}";
        }

        /// <returns>The file, or null when the server has no file at this address (HTTP 404).</returns>
        private async Task<byte[]> DownloadArchive(string url, CancellationToken cancellationToken)
        {
            try
            {
                using (HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false))
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                    {
                        return null;
                    }

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new PragueStockExchangeException($"Downloading {url} failed with HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
                    }

                    return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                }
            }
            catch (HttpRequestException e)
            {
                throw new PragueStockExchangeException($"Downloading {url} failed", e);
            }
            catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested)
            {
                // HttpClient reports its own timeout as a cancellation
                throw new PragueStockExchangeException($"Downloading {url} timed out", e);
            }
        }

        private List<PragueStockExchangeCsvRow> ReadArchive(byte[] archive, DateTime date, string url)
        {
            string requiredFile = RESULT_FILE_NAME.Replace("{DATE}", date.ToString(DATE_FORMAT));

            try
            {
                using (var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read))
                {
                    ZipArchiveEntry entry = zip.Entries.FirstOrDefault(e => e.Name == requiredFile);

                    if (entry == null)
                    {
                        throw new PragueStockExchangeException($"{url} does not contain {requiredFile}");
                    }

                    using (Stream csv = entry.Open())
                    {
                        return _parser.GetDataFromStream(csv);
                    }
                }
            }
            catch (InvalidDataException e)
            {
                throw new PragueStockExchangeException($"{url} is not a valid zip file", e);
            }
        }

        public void ValidateDate(DateTime date)
        {
            if (date > DateTime.Now)
            {
                throw new ArgumentOutOfRangeException(nameof(date), $"Cannot be in future");
            }

            if (date.Year < MIN_YEAR)
            {
                throw new ArgumentOutOfRangeException(nameof(date), $"Minimal year is {MIN_YEAR}");
            }

            if (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday)
            {
                throw new ArgumentOutOfRangeException(nameof(date), "Cannot be saturday or sunday, these are not trading days");
            }
        }
    }
}
