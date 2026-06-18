FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["src/EyeCareEHR.Web/EyeCareEHR.Web.csproj",             "EyeCareEHR.Web/"]
COPY ["src/EyeCareEHR.Core/EyeCareEHR.Core.csproj",           "EyeCareEHR.Core/"]
COPY ["src/EyeCareEHR.Infrastructure/EyeCareEHR.Infrastructure.csproj", "EyeCareEHR.Infrastructure/"]
RUN dotnet restore "EyeCareEHR.Web/EyeCareEHR.Web.csproj"
COPY src/ .
WORKDIR "/src/EyeCareEHR.Web"
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
RUN addgroup --system --gid 1001 eyecare && adduser --system --uid 1001 --gid 1001 eyecare
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir -p logs uploads && chown -R eyecare:eyecare /app
USER eyecare
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=10s --retries=3 CMD curl -f http://localhost:8080/health || exit 1
ENTRYPOINT ["dotnet", "EyeCareEHR.Web.dll"]
