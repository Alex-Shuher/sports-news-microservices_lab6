using Prometheus;

namespace lb5_SportNews
{
    public static class MetricsRegistry
    {
        // Счётчик ошибок (обновляется из контроллера)
        public static readonly Counter ErrorCounter = Metrics
            .CreateCounter("api_errors_total", "Total API errors",
                new CounterConfiguration { LabelNames = new[] { "error_code", "serviceSN" } });

        public static readonly Counter HTTPCounter = Metrics
            .CreateCounter("http_counter_total", "Total http counter",
                new CounterConfiguration { LabelNames = new[] { "http", "serviceSN", "issuccessfully" } });

        // GAUGE — состояние подключения (1 = alive, 0 = dead)
        public static readonly Gauge MongoDbConnectionGauge = Metrics
            .CreateGauge("mongodb_connection_status", "1 if DB is reachable");
    }
}
