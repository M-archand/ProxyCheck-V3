using System;
using System.Collections.Generic;
using System.Net;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// One answer of the API. The entries are found under the text that was sent, every other key is unknown.
    /// </summary>
    internal sealed class ApiAnswer
    {
        public ApiAnswer(Dictionary<string, JsonElement> values, IEnumerable<IPAddress> ipAddresses,
            IEnumerable<string> emailAddresses)
        {
            var json = new JsonSection(values);
            Status = json.TakeString("status") switch
            {
                "ok" => StatusResult.OK,
                "warning" => StatusResult.Warning,
                "denied" => StatusResult.Denied,
                "error" => StatusResult.Error,
                _ => null
            };
            Message = json.TakeString("message");
            Node = json.TakeString("node");
            ApiVersion = json.TakeString("version");
            QueryTime = json.TakeInt32("query_time") is { } milliseconds ? TimeSpan.FromMilliseconds(milliseconds) : null;

            foreach (var ip in ipAddresses)
            {
                if (json.TakeSection(ip.ToString(), e => new IpResult(e)) is { } result)
                    Results.Add(ip, result);
            }

            foreach (var email in emailAddresses)
            {
                if (json.TakeSection(email, e => new EmailResult(e)) is { } result)
                    EmailResults.Add(email, result);
            }

            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// Null when the answer has no known status. Such an answer must never count as a success
        /// </summary>
        public StatusResult? Status { get; }

        public string? Message { get; }

        public string? Node { get; }

        public string? ApiVersion { get; }

        public TimeSpan? QueryTime { get; }

        public Dictionary<IPAddress, IpResult> Results { get; } = new();

        public Dictionary<string, EmailResult> EmailResults { get; } = new();

        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }
    }
}
