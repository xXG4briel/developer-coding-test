FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet build -c Release

FROM build AS test
ENTRYPOINT ["dotnet", "test", "--no-build", "-c", "Release", "--verbosity", "normal"]

FROM build AS publish
RUN dotnet publish HackerNews.Api/HackerNews.Api.csproj -c Release -o /app --no-self-contained --no-build

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=publish /app .
USER app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "HackerNews.Api.dll"]
