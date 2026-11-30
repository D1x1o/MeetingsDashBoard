from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, EmailStr
from pwdlib import PasswordHash
from database import get_connection
import mysql.connector

app = FastAPI(title="Meetings DashBoard API", version="0.1")

password_hasher = PasswordHash.recommended()

class LoginRequest(BaseModel):
    email: EmailStr
    password: str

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
        cursor.execute("SELECT id, email, firstName, middleName, lastName, isActive, createdAt, updatedAt FROM USERS")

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
        cursor.execute("SELECT id, email, firstName, middleName, lastName, isActive, createdAt, updatedAt FROM users WHERE id = %s", (user_id,))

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
        cursor.execute("SELECT id, email, passwordHash, firstName, lastName, middleName, isActive FROM users WHERE email = %s", (data.email,))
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
                "middleName": user["middleName"]
            }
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