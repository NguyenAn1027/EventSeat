FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json ./
COPY src/EventSeat.Web/EventSeat.Web.csproj src/EventSeat.Web/
RUN dotnet restore src/EventSeat.Web/EventSeat.Web.csproj
COPY src/EventSeat.Web/ src/EventSeat.Web/
RUN dotnet publish src/EventSeat.Web/EventSeat.Web.csproj -c Release -o /app --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "EventSeat.Web.dll"]
