using Raavi.Integrations.Connectors;

namespace Raavi.Tests.Wiki;

public sealed class JiraRestApiTests
{
    [Theory]
    [InlineData("https://acme.atlassian.net", JiraRestApi.Level.Three)]
    [InlineData("https://jira.corp.example/", JiraRestApi.Level.Two)]
    public void Base_url_guesses_api_level(string url, JiraRestApi.Level expected) =>
        Assert.Equal(expected, JiraRestApi.GuessFromBaseUrl(url));

    [Theory]
    [InlineData(JiraRestApi.Level.Two, "rest/api/2")]
    [InlineData(JiraRestApi.Level.Three, "rest/api/3")]
    public void Prefix_matches_level(JiraRestApi.Level level, string prefix) =>
        Assert.Equal(prefix, JiraRestApi.Prefix(level));
}