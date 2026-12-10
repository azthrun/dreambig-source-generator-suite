# Publish to nuget.org via Trusted Publishing, never an API key

The release workflow authenticates to nuget.org through NuGet Trusted Publishing (GitHub OIDC exchanged for a short-lived key). No long-lived NuGet API key exists in repository secrets, so there is nothing to leak or rotate. Publishing therefore only works from the configured GitHub workflow in this repository.
