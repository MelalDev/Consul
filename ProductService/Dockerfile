# Use official .NET 9 SDK image for building
FROM mcr.microsoft.com/dotnet/sdk:9.0-alpine AS build
WORKDIR /src

# Copy csproj and restore dependencies
COPY *.csproj .
RUN dotnet restore

# Copy source and build
COPY . .
RUN dotnet publish -c Release -o /app

# Final runtime image
FROM mcr.microsoft.com/dotnet/aspnet:9.0-alpine AS runtime
WORKDIR /app
COPY --from=build /app ./

# Install curl for health checks and debugging
RUN apk add --no-cache curl

# Expose ProductService port
EXPOSE 5001

ENTRYPOINT ["dotnet", "ProductService.dll"]
