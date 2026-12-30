# Build from the src folder, as compose.yaml does: the server shares some code with the cat.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY TaskbarKitty/Cat/*.cs TaskbarKitty/Cat/*.png TaskbarKitty/Cat/
COPY TaskbarKitty/Cat/app/nunito.woff2 TaskbarKitty/Cat/app/
COPY TaskbarKitty.Server/*.cs TaskbarKitty.Server/*.csproj TaskbarKitty.Server/phone.* TaskbarKitty.Server/alert.js TaskbarKitty.Server/
RUN dotnet publish TaskbarKitty.Server -c Release -o /app && mkdir /data

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled
WORKDIR /app
COPY --from=build /app .
# The image runs as this user, not as root.
COPY --from=build --chown=1654:1654 /data /data
ENV KITTY_DATA=/data
VOLUME /data
EXPOSE 8080
ENTRYPOINT ["dotnet", "TaskbarKitty.Server.dll"]
