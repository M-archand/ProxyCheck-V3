using System;
using System.Collections.Concurrent;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace ProxyCheck
{
    /// <summary>
    /// Thread-safe cache provider that keeps results in memory
    /// </summary>
    /// <remarks>
    /// <para>A result is valid for the maximum age, or until its <see cref="DetectionHistory.DelistDateTime"/> if this
    /// date comes first. A detection whose date has passed is not returned, unless
    /// <see cref="DetectionHistory.Delisted"/> is true. Then the listing is over, and only the maximum age counts.</para>
    /// <para>There is no size limit. Each entry keeps the original text of the API: a clean IP address takes about 4 KB,
    /// and one with an operator about 6.5 KB.</para>
    /// </remarks>
    public class SimpleInMemoryCache : IProxyCheckCacheProvider
    {
        private static readonly TimeSpan CleanupInterval = TimeSpan.FromMinutes(1);

        private readonly ConcurrentDictionary<CacheKey, CacheEntry> _entries = new();
        private readonly TimeSpan _maxCacheAge = TimeSpan.FromHours(1);
        private long _nextCleanupTicks;

        private readonly record struct CacheKey(object Address, ProxyCheckRequestOptions Options);

        private readonly record struct CacheEntry(object Result, DateTimeOffset ExpiresAt);

        /// <summary>
        /// Creates the cache with a maximum age of one hour
        /// </summary>
        public SimpleInMemoryCache()
        {
        }

        /// <summary>
        /// Creates the cache with the given maximum age
        /// </summary>
        /// <param name="maxCacheAge">The longest time that a result stays valid after it was stored.
        /// <see cref="TimeSpan.MaxValue"/> means no limit</param>
        /// <exception cref="ArgumentOutOfRangeException">The age is negative</exception>
        public SimpleInMemoryCache(TimeSpan maxCacheAge)
        {
            if (maxCacheAge < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(maxCacheAge), maxCacheAge, "Must not be negative");

            _maxCacheAge = maxCacheAge;
        }

        /// <inheritdoc/>
        public ValueTask<IpResult?> GetAsync(IPAddress ipAddress, ProxyCheckRequestOptions options,
            CancellationToken cancellationToken = default)
            => ValueTask.FromResult((IpResult?)Get(ipAddress, options));

        /// <inheritdoc/>
        public ValueTask SetAsync(IPAddress ipAddress, ProxyCheckRequestOptions options, IpResult result,
            CancellationToken cancellationToken = default)
        {
            Set(ipAddress, options, result, result.DetectionHistory);
            return ValueTask.CompletedTask;
        }

        /// <inheritdoc/>
        public ValueTask<EmailResult?> GetAsync(string emailAddress, ProxyCheckRequestOptions options,
            CancellationToken cancellationToken = default)
            => ValueTask.FromResult((EmailResult?)Get(emailAddress, options));

        /// <inheritdoc/>
        public ValueTask SetAsync(string emailAddress, ProxyCheckRequestOptions options, EmailResult result,
            CancellationToken cancellationToken = default)
        {
            Set(emailAddress, options, result, null);
            return ValueTask.CompletedTask;
        }

        private object? Get(object address, ProxyCheckRequestOptions options)
        {
            if (!_entries.TryGetValue(new CacheKey(address, options), out var entry))
                return null;

            return entry.ExpiresAt > DateTimeOffset.UtcNow ? entry.Result : null;
        }

        private void Set(object address, ProxyCheckRequestOptions options, object result, DetectionHistory? history)
        {
            var now = DateTimeOffset.UtcNow;
            RemoveExpired(now);

            // A very long age, such as TimeSpan.MaxValue, must not overflow.
            var expiresAt = _maxCacheAge < DateTimeOffset.MaxValue - now ? now + _maxCacheAge : DateTimeOffset.MaxValue;

            // A date in the past only means that the listing is over when the API says so. Otherwise the entry is stored
            // as expired, so it also replaces an older one.
            if (history?.DelistDateTime is { } delistAt && delistAt < expiresAt && (delistAt > now || history.Delisted != true))
                expiresAt = delistAt;

            _entries[new CacheKey(address, options)] = new CacheEntry(result, expiresAt);
        }

        private void RemoveExpired(DateTimeOffset now)
        {
            var nextCleanupTicks = Interlocked.Read(ref _nextCleanupTicks);
            if (now.UtcTicks < nextCleanupTicks)
                return;

            // Only the caller that moves the next cleanup forward sweeps, the rest skip this round.
            var movedCleanup = Interlocked.CompareExchange(
                ref _nextCleanupTicks,
                (now + CleanupInterval).UtcTicks,
                nextCleanupTicks) == nextCleanupTicks;
            if (!movedCleanup)
                return;

            foreach (var entry in _entries)
            {
                // A record refreshed between this check and the removal is dropped too. That only
                // costs one extra lookup.
                if (entry.Value.ExpiresAt <= now)
                    _entries.TryRemove(entry.Key, out _);
            }
        }
    }
}
