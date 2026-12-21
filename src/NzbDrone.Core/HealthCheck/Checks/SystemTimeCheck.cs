using System;
using NLog;
using NzbDrone.Common.Cloud;
using NzbDrone.Common.Http;
using NzbDrone.Core.Localization;

namespace NzbDrone.Core.HealthCheck.Checks
{
    public class SystemTimeCheck : HealthCheckBase
    {
        private readonly IHttpClient _client;
        private readonly IHttpRequestBuilderFactory _cloudRequestBuilder;
        private readonly Logger _logger;

        public SystemTimeCheck(IHttpClient client, Logger logger, ILocalizationService localizationService)
            : base(localizationService)
        {
            _client = client;
            _cloudRequestBuilder = new HttpRequestBuilder(GamarrConnectivity.ReferenceUrl).CreateFactory();
            _logger = logger;
        }

        public override HealthCheck Check()
        {
            try
            {
                var request = _cloudRequestBuilder.Create().Build();
                request.SuppressHttpError = true;

                var response = _client.Execute(request);
                var dateHeader = response.Headers.GetSingleValue("Date");

                if (dateHeader == null || !DateTime.TryParse(dateHeader, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var serverTime))
                {
                    _logger.Debug("No usable Date header from {0}, skipping system time check", GamarrConnectivity.ReferenceUrl);
                    return new HealthCheck(GetType());
                }

                var systemTime = DateTime.UtcNow;

                // +/- more than 1 day
                if (Math.Abs(serverTime.Subtract(systemTime).TotalDays) >= 1)
                {
                    _logger.Error("System time mismatch. SystemTime: {0} Expected Time: {1}. Update system time", systemTime, serverTime);
                    return new HealthCheck(GetType(), HealthCheckResult.Error, _localizationService.GetLocalizedString("SystemTimeHealthCheckMessage"), "#system-time-off");
                }
            }
            catch (Exception e)
            {
                _logger.Warn(e, "Unable to verify system time");
            }

            return new HealthCheck(GetType());
        }
    }
}
