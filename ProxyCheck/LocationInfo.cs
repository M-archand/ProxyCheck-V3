using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// Where an IP address is located
    /// </summary>
    public sealed class LocationInfo
    {
        internal LocationInfo(JsonElement element)
        {
            var json = new JsonSection(element);
            ContinentName = json.TakeString("continent_name");
            ContinentCode = json.TakeString("continent_code");
            CountryName = json.TakeString("country_name");
            CountryCode = json.TakeString("country_code");
            RegionName = json.TakeString("region_name");
            RegionCode = json.TakeString("region_code");
            CityName = json.TakeString("city_name");
            PostalCode = json.TakeString("postal_code");
            Latitude = json.TakeDouble("latitude");
            Longitude = json.TakeDouble("longitude");
            TimeZone = json.TakeString("timezone");
            Currency = json.TakeSection("currency", e => new CurrencyInfo(e));
            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// The name of the continent
        /// </summary>
        public string? ContinentName { get; }

        /// <summary>
        /// The code of the continent, such as <c>EU</c>
        /// </summary>
        public string? ContinentCode { get; }

        /// <summary>
        /// The name of the country
        /// </summary>
        public string? CountryName { get; }

        /// <summary>
        /// The ISO code of the country, such as <c>GB</c>
        /// </summary>
        public string? CountryCode { get; }

        /// <summary>
        /// The name of the region
        /// </summary>
        public string? RegionName { get; }

        /// <summary>
        /// The code of the region
        /// </summary>
        public string? RegionCode { get; }

        /// <summary>
        /// The city of the IP address
        /// </summary>
        /// <remarks>
        /// This may not be the exact city
        /// </remarks>
        public string? CityName { get; }

        /// <summary>
        /// The postal code
        /// </summary>
        public string? PostalCode { get; }

        /// <summary>
        /// The latitude of the IP address
        /// </summary>
        /// <remarks>
        /// This is not the exact location of the IP address
        /// </remarks>
        public double? Latitude { get; }

        /// <summary>
        /// The longitude of the IP address
        /// </summary>
        /// <remarks>
        /// This is not the exact location of the IP address
        /// </remarks>
        public double? Longitude { get; }

        /// <summary>
        /// The name of the time zone, such as <c>Europe/London</c>
        /// </summary>
        public string? TimeZone { get; }

        /// <summary>
        /// The currency of the country
        /// </summary>
        public CurrencyInfo? Currency { get; }

        /// <summary>
        /// Values of this section that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }
    }
}
