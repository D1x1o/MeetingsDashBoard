from pwdlib import PasswordHash
from database import get_connection
from getpass import getpass

password_hasher = PasswordHash.recommended()
email = input("email: ")
password = getpass("пароль: ")

password_hash = password_hasher.hash(password)
connection = get_connection()
cursor = connection.cursor()

try:
    cursor.execute("UPDATE users SET passwordHash = %s WHERE email = %s", (password_hash, email))
    connection.commit()
    if cursor.rowcount == 1:
        print("Пароль обновлёл!")
    else:
        print("ПОльзователь не найден или пароль не изменён!")
finally:
    cursor.close()
    connection.close()