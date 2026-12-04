using Microsoft.Extensions.Logging;

namespace MSchemaDotNet.Tests
{
    public sealed class TestContextLoggerProvider(TestContext testContext) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new TestContextLogger(testContext, categoryName);

        public void Dispose() { }

        private sealed class TestContextLogger(TestContext testContext, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
                Exception? exception, Func<TState, Exception?, string> formatter)
            {
                testContext.WriteLine($"[{logLevel}] {category}: {formatter(state, exception)}");
                if (exception != null)
                {
                    testContext.WriteLine(exception.ToString());
                }
            }
        }
    }
}
