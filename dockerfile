# Stage 1: Build & Publish Stage
# Use the full .NET 10 SDK image to restore dependencies and compile the API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

# Set the working directory for building the source code
WORKDIR /src

# Copy the project file first to leverage Docker layer caching for NuGet packages
COPY OBManagementAPI.csproj ./

# Restore all NuGet dependencies defined in the .csproj file
RUN dotnet restore OBManagementAPI.csproj

# Copy the remaining backend source code into the container
COPY . ./

# Compile and publish the app in Release mode without generating a native OS executable
RUN dotnet publish OBManagementAPI.csproj -c Release -o /app/publish \
    /p:UseAppHost=false --no-restore


# Stage 2: Production Runtime Stage
# Chiseled "extra" variant: same Ubuntu Noble (glibc) as before, includes
# ICU/OpenSSL for full globalization support, but drops the OS shell, package
# manager and apt tooling from the final image.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS final

# Set the working directory for the running application
WORKDIR /app

# Copy the published binaries from the build stage and assign ownership to the
# built-in non-root user (APP_UID=1654) so runtime uploads stay writable.
COPY --chown=1654:1654 --from=build /app/publish .

# Configure Kestrel to listen on HTTP port 8080 across all network interfaces in Production mode
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production

# Document that the container listens on port 8080
EXPOSE 8080

# Run as the built-in non-root user shipped with the chiseled image
USER $APP_UID

# Start the ASP.NET Core Web API
ENTRYPOINT ["dotnet", "OBManagementAPI.dll"]
