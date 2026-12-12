using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

var main = builder
    .AddDotnetProject("main", "../GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj")
    .WithHttpHealthCheck("/health");

var matchTracker = builder
    .AddDotnetProject("match-tracker", "../GitcgNetCord.MatchTracker/GitcgNetCord.MatchTracker.csproj")
    .WithHttpHealthCheck("/health");

var internalApi = builder
    .AddDotnetProject("internal-api", "../GitcgNetCord.InternalApi/GitcgNetCord.InternalApi.csproj")
    .WithHttpHealthCheck("/health");

var useRemoteRedis = builder.Configuration
    .GetValue<bool>("AppBuilderOptions:UseRemoteRedis");
if (useRemoteRedis)
{
    var isRedisConnectionStringEmpty = string.IsNullOrWhiteSpace(
        builder.Configuration.GetConnectionString("redis")
    );
    if (!isRedisConnectionStringEmpty)
    {
        var redisConnectionString = builder
            .AddConnectionString("redis");

        main.WithReference(redisConnectionString);
        matchTracker.WithReference(redisConnectionString);
        internalApi.WithReference(redisConnectionString);
    }
}
else
{
    var redis = builder
        .AddRedis("redis")
        .WithDataVolume();
    
    main.WithReference(redis).WaitFor(redis);
    matchTracker.WithReference(redis).WaitFor(redis);
    internalApi.WithReference(redis).WaitFor(redis);
}

var useRemotePostgres = builder.Configuration
    .GetValue<bool>("AppBuilderOptions:UseRemotePostgres");

const string postgresResourceName = "gitcgnetcorddb";
if (useRemotePostgres)
{
    var isPostgresConnectionStringEmpty = string.IsNullOrWhiteSpace(
        builder.Configuration.GetConnectionString(postgresResourceName)
    );
    if (!isPostgresConnectionStringEmpty)
    {
        var gitcgnetcorddbConnectionString = builder
            .AddConnectionString(postgresResourceName);

        main.WithReference(gitcgnetcorddbConnectionString);
        matchTracker.WithReference(gitcgnetcorddbConnectionString);
        internalApi.WithReference(gitcgnetcorddbConnectionString);
    }
}
else
{
    var postgresPassword = builder.AddParameter(
        name: "postgresql-password",
        value: "PGPASSWORD"
    );

    var postgres = builder.AddPostgres(
        name: "postgresql",
        password: postgresPassword
    );

    postgres
        .WithDataVolume()
        .WithPgAdmin();

    var gitcgnetcorddb = postgres
        .AddDatabase(postgresResourceName, "gitcgnetcord");

    main.WithReference(gitcgnetcorddb).WaitFor(gitcgnetcorddb);
    matchTracker.WithReference(gitcgnetcorddb).WaitFor(gitcgnetcorddb);
    internalApi.WithReference(gitcgnetcorddb).WaitFor(gitcgnetcorddb);
}

builder.Build().Run();