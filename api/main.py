from fastapi import FastAPI, HTTPException
from database import get_connection
import mysql.connector

app = FastAPI(title="Meetings DashBoard API", version="0.1")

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
        cursor.execute("SELECT * FROM USERS")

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
        cursor.execute("SELECT * FROM users WHERE id = %s", (user_id,))

        user = cursor.fetchone()
        if user is None:
          raise HTTPException(status_code=404, detail="User not found")
        return user
    except mysql.connector.Error:
        raise HTTPException(status_code=500, detail="Database error")
    finally:
        cursor.close()
        connection.close()
