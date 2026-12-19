FROM mariadb:11.4 AS test-db
HEALTHCHECK --interval=2s --timeout=5s --retries=45 CMD healthcheck.sh --connect --innodb_initialized

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
ARG VER=/p:Version=1.2.0-dev
WORKDIR /src
COPY . .
ARG SourceRevisionId
RUN test "$BUILD_CONFIGURATION" = Release && mkdir -p .nugs && \
    BUILD_ONLY=1 bash ci/packages.sh "${VER#/p:Version=}"
