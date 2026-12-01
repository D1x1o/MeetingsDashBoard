from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, EmailStr, Field
from pwdlib import PasswordHash
from database import get_connection
import mysql.connector
import secrets
import string
import re
from typing import Optional

app = FastAPI(title="Meetings DashBoard API", version="0.1")

password_hasher = PasswordHash.recommended()

TOKEN_RE = re.compile(r"[A-Za-z0-9]{15}")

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



@app.post("/admin/tokens/save")
def admin_save_token(body: TokenRequest):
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
