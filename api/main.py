from fastapi import FastAPI, HTTPException, Depends
from fastapi.security import HTTPAuthorizationCredentials, HTTPBearer
from pydantic import BaseModel, EmailStr, Field
from pwdlib import PasswordHash
from database import get_connection
import mysql.connector
import secrets
import string
import re
import os
from datetime import datetime, timedelta, timezone
import jwt, secrets 
from dotenv import load_dotenv
from typing import Optional

app = FastAPI(title="Meetings DashBoard API", version="0.1")

load_dotenv()

password_hasher = PasswordHash.recommended()

TOKEN_RE = re.compile(r"[A-Za-z0-9]{15}")


ADMIN_ROLE = 0                  
ALLOWED_ROLES = {1, 2, 3}       

EMAIL_RE = re.compile(r"^[^@\s]+@[^@\s]+\.[^@\s]+$")
TOKEN_RE = re.compile(r"[A-Za-z0-9]{15}")

bearer = HTTPBearer()
SECRET_KEY = os.environ["JWT_SECRET"]
class LoginRequest(BaseModel):
    email: EmailStr
    password: str

class TokenRequest(BaseModel):
    token: str

class RegisterRequest(BaseModel):
    email: EmailStr
    passwordHash: str = Field(min_lenght=8,max_lenght=128)
    firstName: str = Field(min_lenght=1,max_lenght=100)
    middleName: str = Field(min_lenght=1,max_lenght=100)
    lastName: Optional[str] = Field(default=None, max_lenght=100)

ID_ALPHABET = string.ascii_uppercase + string.digits

def generate_id() -> str:
    parts =["".join(secrets.choise(ID_ALPHABET) for _ in range(4)) for _ in range(3)]
    return "-".join(parts)

def gererate_unique_id(cursor) -> str:
    while True:
        new_id = generate_id()
        cursor.execute("SELECT 1 FROM users WHERE id = %s", (new_id,))
        if cursor.fetchone is None:
            return new_id


@app.get("/")
def home():
    return {
        "message": "Meeting Board API",
        "status": "running"
    }


@app.get("/users")
def get_users():
    connection = get_connection()
    cursor = connection.cursor(dictionary= True)
    try:
        cursor.execute("SELECT id, email, firstName, middleName, lastName, isActive, createdAt, updatedAt, role FROM USERS")

        return cursor.fetchall()
    
    except mysql.connector.Error:
        raise HTTPException(status_code=500, detail="Database error")
    finally:
        cursor.close()
        connection.close()


@app.get("/user/{user_id}")
def get_user(user_id: str):
    connection = get_connection()
    cursor = connection.cursor(dictionary=True)
    try:
        cursor.execute("SELECT id, email, firstName, middleName, lastName, isActive, createdAt, updatedAt, role FROM users WHERE id = %s", (user_id,))

        user = cursor.fetchone()
        if user is None:
          raise HTTPException(status_code=404, detail="User not found")
        return user
    except mysql.connector.Error:
        raise HTTPException(status_code=500, detail="Database error")
    finally:
        cursor.close()
        connection.close()

@app.post("/login")
def login(data: LoginRequest):
    connection = None
    cursor = None

    try:
        connection = get_connection()
        cursor = connection.cursor(dictionary=True)
        cursor.execute("SELECT id, email, passwordHash, firstName, lastName, middleName, isActive, role FROM users WHERE email = %s", (data.email,))
        user = cursor.fetchone()

        if user is None:
            raise HTTPException(status_code=401, detail="Неверный Email или пароль")
        if not password_hasher.verify(data.password, user["passwordHash"]):
            raise HTTPException(status_code=401,detail="Неверный Email или пароль")
        if not user["isActive"]:
            raise HTTPException(status_code=403,detail="Аккаунт не активен")
        return {
            "success": True,
            "message": "Авторизация успешна",
            "user": {
                "id": user["id"],
                "email": user["email"],
                "firstName": user["firstName"],
                "lastName": user["lastName"],
                "middleName": user["middleName"],
                "role": user["role"]
            },
        }
    except HTTPException:
        raise
    except mysql.connector.Error:
        raise HTTPException(status_code=500,detail="Ошибка базы данных")
    finally:
        if cursor:
            cursor.close()
        if connection:
            connection.close()



@app.post("/register", status_code=201)
def register(data: RegisterRequest):
    connection: None
    cursor: None

    try:
        connection = get_connection()
        cursor = connection.cursor(dictionary = True)
        user_id = gererate_unique_id()
        password_hash = password_hasher.hash(data.passwordHash)
        cursor.execute("""INSERT INTO user (id, passwordHash, firstName, middleName, lastName, isActive, createdAt, updatedAt) 
                                    VALUES (%s, %s, %s, %s, %s, %s, now(), now())""", (user_id, data.email, password_hash, data.firstName, data.middleName, data.lastName, 1),)
        connection.commit()

        return{
            "succses": True,
            "message": "Пользователь создан",
            "user":{
                "id": user_id,
                "email": data.email,
                "firstName": data.firstName,
                "middleName": data.middleName,
                "lastName": data.lastName,
            },
        }

    except HTTPException:
        raise
    except mysql.connector.IntegrityError:
        if connection:
            connection.rollback()
        raise HTTPException(status_code=409, detail="Пользователь с таким email уже существует")
    except mysql.connector.Error:
        if connection:
            connection.rollback()
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
    finally:
        if cursor:
            cursor.close()
        if connection:
            connection.close()



#@app.post("/admin/tokens/save")
#def admin_save_token(body: TokenRequest):
#    if not TOKEN_RE.fullmatch(body.token):
#        raise HTTPException(status_code=400, detail="Токен должен состоять из 15 латинских букв и цифр")
# 
#    connection = get_connection()
#    cursor = connection.cursor()
#    try:
#        cursor.execute(
#            "INSERT INTO change_password_tokens (token, activity) VALUES (%s, 1)",
#            (body.token,),
#        )
#        connection.commit()
#        return {"success": True}
#    except mysql.connector.IntegrityError:
#        connection.rollback()
#        raise HTTPException(status_code=409, detail="Такой токен уже существует")
#    except mysql.connector.Error:
#        connection.rollback()
#        raise HTTPException(status_code=500, detail="Database error")
#    finally:
#        cursor.close()
#        connection.close()


#@app.get("/admin/users")
#def admin_list_users():
#    connection = get_connection()
#    cursor = connection.cursor(dictionary=True)
#    try:
#        cursor.execute(
#            "SELECT id, email, firstName, middleName, lastName, role, isActive "
#            "FROM users ORDER BY lastName, firstName"
#        )
#        users = cursor.fetchall()
#        for u in users:
#            u["isActive"] = bool(u["isActive"])
#        return users
#    except mysql.connector.Error:
#        raise HTTPException(status_code=500, detail="Database error")
#    finally:
#        cursor.close()
#        connection.close()
 




def create_token(user_id: str) -> str:
    payload = {"sub": user_id, "exp": datetime.now(timezone.utc) + timedelta(hours=12)}
    return jwt.encode(payload, SECRET_KEY, algorithm="HS256")


def require_admin(creds: HTTPAuthorizationCredentials = Depends(bearer)):
    """Пускает только активного администратора. Роль берётся из БД, а не из токена."""
    try:
        data = jwt.decode(creds.credentials, SECRET_KEY, algorithms=["HS256"])
    except jwt.PyJWTError:
        raise HTTPException(status_code=401, detail="Требуется повторный вход")

    connection = get_connection()
    cursor = connection.cursor(dictionary=True)
    try:
        cursor.execute("SELECT id, role, isActive FROM users WHERE id = %s", (data["sub"],))
        user = cursor.fetchone()
    finally:
        cursor.close()
        connection.close()

    if user is None or not user["isActive"]:
        raise HTTPException(status_code=401, detail="Требуется повторный вход")
    if user["role"] != ADMIN_ROLE:
        raise HTTPException(status_code=403, detail="Недостаточно прав")
    return user

#@app.get("/admin/users")
#def admin_list_users(admin=Depends(require_admin)):
#    connection = get_connection()
#    cursor = connection.cursor(dictionary=True)
#    try:
#        cursor.execute(
#            "SELECT id, email, firstName, middleName, lastName, role, isActive "
#            "FROM users ORDER BY lastName, firstName"
#        )
#        users = cursor.fetchall()
#        for u in users:
#            u["isActive"] = bool(u["isActive"])
#        return users
#    except mysql.connector.Error:
#        raise HTTPException(status_code=500, detail="Database error")
#    finally:
#        cursor.close()
#        connection.close()


class UserUpdate(BaseModel):
    firstName: str
    middleName: Optional[str] = None
    lastName: str
    email: str
    role: int
    isActive: bool


@app.put("/admin/users/{user_id}")
def admin_update_user(user_id: str, body: UserUpdate, admin=Depends(require_admin)):
    first = body.firstName.strip()
    last = body.lastName.strip()
    middle = (body.middleName or "").strip() or None
    email = body.email.strip()

    if not first or not last:
        raise HTTPException(status_code=400, detail="Имя и фамилия обязательны")
    if max(len(first), len(last), len(middle or "")) > 100:
        raise HTTPException(status_code=400, detail="Имя, фамилия и отчество: максимум 100 символов")
    if len(email) > 255 or not EMAIL_RE.match(email):
        raise HTTPException(status_code=400, detail="Некорректный email")
    if body.role not in ALLOWED_ROLES:
        raise HTTPException(status_code=400, detail="Недопустимая роль")
    if user_id == admin["id"] and (body.role != ADMIN_ROLE or not body.isActive):
        raise HTTPException(
            status_code=400,
            detail="Нельзя снять с себя роль администратора или отключить свою учётную запись",
        )

    connection = get_connection()
    cursor = connection.cursor()
    try:
        cursor.execute("SELECT 1 FROM users WHERE id = %s", (user_id,))
        if cursor.fetchone() is None:
            raise HTTPException(status_code=404, detail="Пользователь не найден")

        cursor.execute("SELECT 1 FROM users WHERE email = %s AND id <> %s", (email, user_id))
        if cursor.fetchone() is not None:
            raise HTTPException(status_code=409, detail="Этот email уже используется")

        cursor.execute(
            """
            UPDATE users
            SET firstName = %s, middleName = %s, lastName = %s, email = %s,
                role = %s, isActive = %s, updatedAt = NOW()
            WHERE id = %s
            """,
            (first, middle, last, email, body.role, 1 if body.isActive else 0, user_id),
        )
        connection.commit()
        return {"success": True}
    except mysql.connector.Error:
        connection.rollback()
        raise HTTPException(status_code=500, detail="Database error")
    finally:
        cursor.close()
        connection.close()


class TokenRequest(BaseModel):
    token: str


@app.post("/admin/tokens/save")
def admin_save_token(body: TokenRequest, admin=Depends(require_admin)):
    if not TOKEN_RE.fullmatch(body.token):
        raise HTTPException(status_code=400, detail="Токен должен состоять из 15 латинских букв и цифр")

    connection = get_connection()
    cursor = connection.cursor()
    try:
        cursor.execute(
            "INSERT INTO change_password_tokens (token, activity) VALUES (%s, 1)",
            (body.token,),
        )
        connection.commit()
        return {"success": True}
    except mysql.connector.IntegrityError:
        connection.rollback()
        raise HTTPException(status_code=409, detail="Такой токен уже существует")
    except mysql.connector.Error:
        connection.rollback()
        raise HTTPException(status_code=500, detail="Database error")
    finally:
        cursor.close()
        connection.close()

class ResetPasswordRequest(BaseModel):
    email: str
    code: str          
    newPassword: str = Field(min_length=8, max_length=128)


@app.post("/reset_password")
def reset_password(body: ResetPasswordRequest):
    connection = get_connection()
    cursor = connection.cursor(dictionary=True)
    try:
        cursor.execute(
            "SELECT id FROM users WHERE email = %s AND isActive = 1", (body.email.strip(),)
        )
        user = cursor.fetchone()
        if user is None:
            raise HTTPException(status_code=400, detail="Неверный email или токен")
        cursor.execute(
            "UPDATE change_password_tokens SET activity = 0 WHERE token = %s AND activity = 1",
            (body.code.strip(),),
        )
        if cursor.rowcount == 0:
            connection.rollback()
            raise HTTPException(status_code=400, detail="Неверный email или токен")

        cursor.execute(
            "UPDATE users SET passwordHash = %s, updatedAt = NOW() WHERE id = %s",
            (password_hasher.hash(body.newPassword), user["id"]),
        )
        connection.commit()
        return {"success": True}
    except mysql.connector.Error:
        connection.rollback()
        raise HTTPException(status_code=500, detail="Database error")
    finally:
        cursor.close()
        connection.close()
