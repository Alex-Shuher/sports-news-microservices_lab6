#!/bin/sh
set -eu

# Контейнер должен запускаться от root,
# чтобы настроить SSH и запустить sshd
if [ "$(id -u)" -ne 0 ]; then
    echo "Container must start as root" >&2
    exit 1
fi

# Проверяем наличие публичного ключа Ansible
if [ ! -s /run/ansible.pub ]; then
    echo "SSH public key not found: /run/ansible.pub" >&2
    exit 1
fi

# Устанавливаем открытый ключ пользователю ansible
install -o ansible -g ansible -m 600 \
    /run/ansible.pub \
    /home/ansible/.ssh/authorized_keys

# Генерируем SSH host keys
ssh-keygen -A

# Запускаем SSH-сервер
/usr/sbin/sshd

# Запускаем .NET-приложение не от root
exec setpriv \
    --reuid="${APP_UID}" \
    --regid="${APP_GID}" \
    --clear-groups \
    dotnet "/app/${APP_DLL}"
