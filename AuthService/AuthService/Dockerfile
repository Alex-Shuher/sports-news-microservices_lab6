# Этап 1. Базовый образ ASP.NET Runtime
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base

# USER root не указываем: базовый образ aspnet и так стартует от root,
# а приложение в start.sh запускается от APP_UID через setpriv.

# Устанавливаем SSH-сервер, Python и утилиту setpriv; создаём пользователя ansible
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
       openssh-server \
       python3 \
       iproute2 \
       sudo \
       util-linux \
    && rm -rf /var/lib/apt/lists/* \
    && useradd --create-home --shell /bin/bash ansible \
    && usermod -p "$(openssl passwd -6 "$(head -c 32 /dev/urandom | base64)")" ansible \
    && mkdir -p /home/ansible/.ssh /run/sshd \
    && chown -R ansible:ansible /home/ansible/.ssh \
    && chmod 700 /home/ansible/.ssh \
    && echo "ansible ALL=(ALL) NOPASSWD:ALL" >> /etc/sudoers \
    && printf '%s\n' \
        'Port 22' \
        'PubkeyAuthentication yes' \
        'PasswordAuthentication no' \
        'KbdInteractiveAuthentication no' \
        'PermitRootLogin no' \
        'AllowUsers ansible' \
        'AuthorizedKeysFile .ssh/authorized_keys' \
        'StrictModes yes' \
        'UsePAM no' \
        > /etc/ssh/sshd_config

EXPOSE 8080
# EXPOSE 8081 и EXPOSE 22 убраны: 8081 не используется, а SSH-порт пробрасывается в docker-compose (2221:22)

# Этап 2. Сборка приложения
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
ARG APP_PROJECT
WORKDIR /src
COPY ["AuthService.csproj", "./"]
RUN dotnet restore "AuthService.csproj"
COPY . .
RUN dotnet publish "AuthService.csproj" \
    -c "${BUILD_CONFIGURATION}" \
    -o /app/publish \
    /p:UseAppHost=false

# Этап 3. Финальный образ
FROM base AS final
ARG APP_PROJECT
ENV APP_UID=1654
ENV APP_GID=1654
ENV APP_DLL="AuthService.dll"
ENV ASPNETCORE_URLS=http://+:8080

WORKDIR /app
COPY --from=build /app/publish .
COPY start.sh /usr/local/bin/start.sh
RUN chmod 755 /usr/local/bin/start.sh
ENTRYPOINT ["/usr/local/bin/start.sh"]
