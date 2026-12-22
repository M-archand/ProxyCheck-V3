using System;

namespace ProxyCheck
{
    /// <summary>
    /// The settings that separate one cached answer from another. Instances cannot change and are equal when their
    /// values are equal
    /// </summary>
    /// <remarks>
    /// <c>ToString()</c> formats the values in the current culture. A cache provider that builds a text key must format
    /// <see cref="DayLimit"/> with the invariant culture instead.
    /// </remarks>
    public sealed record ProxyCheckRequestOptions
    {
        /// <summary>
        /// How old a detection may be, in days from 0.01 to 60. Null leaves the limit to the API
        /// (Default: null)
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The value is outside 0.01 to 60</exception>
        public double? DayLimit
        {
            get;
            init
            {
                // The negated form also rejects NaN.
                if (value is { } days && !(days >= 0.01 && days <= 60))
                    throw new ArgumentOutOfRangeException(nameof(DayLimit), value, "Must be from 0.01 to 60 days.");

                field = value;
            }
        }
    }
}
