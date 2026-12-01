import re
import secrets
import string
import sys
from getpass import getpass
from typing import Optional

import mysql.connector
from argon2 import PasswordHasher

from database import get_connection

password_hasher = PasswordHasher()  # должен совпадать с хешером в /login

ID_ALPHABET = string.ascii_uppercase + string.digits  # A-Z и 0-9
EMAIL_RE = re.compile(r"^[^@\s]+@[^@\s]+\.[^@\s]+$")


def generate_id() -> str:
    parts = ["".join(secrets.choice(ID_ALPHABET) for _ in range(4)) for _ in range(3)]
    return "-".join(parts)  # например: 7K2P-A9QX-0ZL4


def generate_unique_id(cursor) -> str:
    while True:
        new_id = generate_id()
        cursor.execute("SELECT 1 FROM users WHERE id = %s", (new_id,))
        if cursor.fetchone() is None:
            return new_id


def ask(prompt: str, required: bool = True, max_len: int = 100) -> Optional[str]:
    while True:
        value = input(prompt).strip()
        if not value:
            if required:
                print("  Поле обязательно для заполнения.")
                continue
            return None
        if len(value) > max_len:
            print(f"  Максимум {max_len} символов.")
            continue
        return value


def ask_email() -> str:
    while True:
        email = ask("Email: ", max_len=255)
        if EMAIL_RE.match(email):
            return email
        print("  Некорректный email.")


def ask_password() -> str:
    while True:
        password = getpass("Пароль (мин. 8 символов): ")
        if len(password) < 8:
            print("  Пароль слишком короткий.")
            continue
        if password != getpass("Повторите пароль: "):
            print("  Пароли не совпадают.")
            continue
        return password


def main():
    print("=== Создание пользователя ===")
    email = ask_email()
    password = ask_password()
    first_name = ask("Имя: ")
    middle_name = ask("Фамилия: ")
    last_name = ask("Отчество (Enter, чтобы пропустить): ", required=False)

    connection = None
    cursor = None
    try:
        connection = get_connection()
        cursor = connection.cursor()

        cursor.execute("SELECT 1 FROM users WHERE email = %s", (email,))
        if cursor.fetchone() is not None:
            print("Ошибка: пользователь с таким email уже существует.")
            sys.exit(1)

        user_id = generate_unique_id(cursor)
        password_hash = password_hasher.hash(password)

        cursor.execute(
            """
            INSERT INTO users (id, email, passwordHash, firstName, middleName, lastName, isActive, createdAt, updatedAt, role)
            VALUES (%s, %s, %s, %s, %s, %s, 1, NOW(), NOW(), 1)
            """,
            (user_id, email, password_hash, first_name, middle_name, last_name),
        )
        connection.commit()
        print(f"Готово! Пользователь создан. ID: {user_id}")
    except mysql.connector.Error as e:
        if connection:
            connection.rollback()
        print(f"Ошибка базы данных: {e}")
        sys.exit(1)
    finally:
        if cursor:
            cursor.close()
        if connection:
            connection.close()


if __name__ == "__main__":
    main()
