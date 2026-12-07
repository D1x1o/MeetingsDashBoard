import ctypes
import socket
import subprocess
import sys
import time
import importlib.util
from pathlib import Path

BASE_DIR = Path(__file__).resolve().parent
PORT = 8000
RULE_NAME = "MeetingsDashboard 8000"
TASK_NAME = "MeetingsDashboard"

DB_HOST = "127.0.0.1"
DB_PORT = 3306
# возможные имена службы MySQL, проверяются по очереди
MYSQL_SERVICES = ["MySQL80", "MySQL", "MySQL57", "MariaDB", "mysql"]


def is_admin():
    try:
        return ctypes.windll.shell32.IsUserAnAdmin() != 0
    except Exception:
        return False


def port_open(host, port):
    try:
        with socket.create_connection((host, port), timeout=2):
            return True
    except OSError:
        return False


def firewall_rule_exists(name):
    r = subprocess.run(
        ["netsh", "advfirewall", "firewall", "show", "rule", "name=" + name],
        capture_output=True)
    return r.returncode == 0


def add_firewall_rule(name, port):
    r = subprocess.run(
        ["netsh", "advfirewall", "firewall", "add", "rule",
         "name=" + name, "dir=in", "action=allow",
         "protocol=TCP", "localport=" + str(port)],
        capture_output=True)
    return r.returncode == 0


def start_mysql():
    if port_open(DB_HOST, DB_PORT):
        print("MySQL уже работает")
        return True

    service = None
    for name in MYSQL_SERVICES:
        if subprocess.run(["sc", "query", name], capture_output=True).returncode == 0:
            service = name
            break
    if not service:
        print("Служба MySQL не найдена. Впишите её имя в MYSQL_SERVICES "
              "(посмотреть: Win+R -> services.msc)")
        return False

    print("Запускаю службу {}...".format(service))
    subprocess.run(["net", "start", service], capture_output=True)

    for _ in range(60):  # ждём до 60 секунд
        if port_open(DB_HOST, DB_PORT):
            print("MySQL поднялся")
            return True
        time.sleep(1)
    print("MySQL не отвечает на порту {}".format(DB_PORT))
    return False


def install_autostart():
    if not is_admin():
        print("Для настройки автозапуска запустите терминал от имени администратора")
        return
    cmd = '"{}" "{}"'.format(sys.executable, Path(__file__).resolve())
    r = subprocess.run(
        ["schtasks", "/Create", "/TN", TASK_NAME, "/TR", cmd,
         "/SC", "ONLOGON", "/RL", "HIGHEST", "/F"],
        capture_output=True)
    if r.returncode == 0:
        print("Автозапуск настроен: скрипт будет стартовать при входе в Windows")
    else:
        print("Не удалось создать задачу автозапуска")


def main():
    # Этап 1: пакеты (только если их нет)
    missing = [p for p in ("uvicorn", "fastapi") if importlib.util.find_spec(p) is None]
    if missing:
        subprocess.run([sys.executable, "-m", "pip", "install"] + missing, check=True)
    print("Этап 1: uvicorn и fastapi на месте")

    # Этап 2: брандмауэр
    if firewall_rule_exists(RULE_NAME):
        print("Этап 2: правило брандмауэра уже есть")
    elif not is_admin():
        print("Этап 2: нет прав администратора, правило не добавлено")
    elif add_firewall_rule(RULE_NAME, PORT):
        print("Этап 2: правило для порта {} добавлено".format(PORT))
    else:
        print("Этап 2: не удалось добавить правило")

    # Этап 3: база данных
    if not start_mysql():
        print("Этап 3: БД не поднялась, API всё равно запускаю")

    # Этап 4: API
    try:
        subprocess.run(
            [sys.executable, "-m", "uvicorn", "main:app",
             "--host", "0.0.0.0", "--port", str(PORT)],
            cwd=BASE_DIR)
    except KeyboardInterrupt:
        print("Сервер остановлен")


if __name__ == "__main__":
    if "--install-autostart" in sys.argv:
        install_autostart()
    else:
        main()