# syntax=docker/dockerfile:1
ARG JAVA_VERSION=21

# Build stage. The wrapper keeps the container build aligned with the Gradle
# version committed in this service.
FROM eclipse-temurin:${JAVA_VERSION}-jdk-jammy AS builder

SHELL ["/bin/bash", "-o", "pipefail", "-c"]

WORKDIR /workspace

COPY gradlew settings.gradle.kts build.gradle.kts ./
COPY gradle/ gradle/

# Windows checkouts turn gradlew into CRLF, which Linux cannot run.
RUN sed -i 's/\r$//' gradlew && chmod +x gradlew

COPY src/ src/

RUN --mount=type=cache,target=/root/.gradle \
    ./gradlew clean bootJar --no-daemon -x test \
    && jar_path="$(find build/libs -maxdepth 1 -type f -name '*.jar' ! -name '*-plain.jar' | head -n 1)" \
    && test -n "$jar_path" \
    && cp "$jar_path" /workspace/app.jar

# Shared runtime base containing the JRE, healthcheck tool, and non-root user.
FROM eclipse-temurin:${JAVA_VERSION}-jre-jammy AS runtime-base

WORKDIR /app

# Keep curl unpinned so base-image security rebuilds do not break when Ubuntu drops older package versions.
# hadolint ignore=DL3008
RUN apt-get update \
    && apt-get install --no-install-recommends --yes curl \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd --system --gid 10001 spring \
    && useradd --system --uid 10001 --gid 10001 --home-dir /app --shell /usr/sbin/nologin spring

USER 10001:10001

ENV SERVER_PORT=8080
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD ["curl", "--fail", "--silent", "http://127.0.0.1:8080/health"]

ENTRYPOINT ["java", "-jar", "/app/app.jar"]

# CI target: packages the exact bootJar already compiled and tested in build-and-test.
FROM runtime-base AS runtime-prebuilt

ARG JAR_FILE=build/libs/app.jar
COPY --chown=spring:spring ${JAR_FILE} /app/app.jar

# Default local target: builds the JAR from source inside the builder stage.
FROM runtime-base AS runtime

COPY --from=builder --chown=spring:spring /workspace/app.jar /app/app.jar
