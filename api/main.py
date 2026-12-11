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
import math
import threading
import time
from datetime import datetime, timedelta, timezone
import jwt, secrets 
from dotenv import load_dotenv
from typing import Optional

app = FastAPI(title="Meetings DashBoard API", version="0.1")

load_dotenv()

password_hasher = PasswordHash.recommended()

TOKEN_RE = re.compile(r"[A-Za-z0-9]{15}")


ADMIN_ROLE = 0                  
ALLOWED_ROLES = {0, 1, 2, 3}       

EMAIL_RE = re.compile(r"^[^@\s]+@[^@\s]+\.[^@\s]+$")
TOKEN_RE = re.compile(r"[A-Za-z0-9]{15}")

bearer = HTTPBearer(auto_error=False)   # без токена отвечаем сами, по-русски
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
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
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
          raise HTTPException(status_code=404, detail="Пользователь не найден")
        return user
    except mysql.connector.Error:
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
    finally:
        cursor.close()
        connection.close()

# ---------- защита от подбора пароля ----------
LOCK_AFTER_FAILS = 2        # после стольких неверных попыток подряд вход блокируется
LOCK_SECONDS = 10           # на сколько секунд; каждая следующая неверная попытка снова блокирует на столько же
FAIL_WINDOW = 15 * 60       # если неверных попыток долго не было, счётчик сбрасывается (секунды)

_attempts = {}              # email -> {"fails": int, "locked_until": float, "last": float}
_attempts_lock = threading.Lock()


def _attempt_key(email: str) -> str:
    return email.strip().lower()


def login_lock_remaining(email: str) -> int:
    """Сколько секунд ещё действует блокировка (0, если вход свободен)."""
    with _attempts_lock:
        rec = _attempts.get(_attempt_key(email))
        if rec is None:
            return 0
        left = rec["locked_until"] - time.monotonic()
        return math.ceil(left) if left > 0 else 0


def login_register_failure(email: str) -> int:
    """Записывает неверную попытку. Возвращает секунды блокировки (0, если блокировки нет)."""
    now = time.monotonic()
    with _attempts_lock:
        if len(_attempts) > 1000:   # чистим старые записи, чтобы словарь не разрастался
            for k in [k for k, r in _attempts.items() if now - r["last"] > FAIL_WINDOW]:
                del _attempts[k]

        rec = _attempts.setdefault(_attempt_key(email), {"fails": 0, "locked_until": 0.0, "last": now})
        if now - rec["last"] > FAIL_WINDOW:
            rec["fails"] = 0
        rec["fails"] += 1
        rec["last"] = now

        if rec["fails"] >= LOCK_AFTER_FAILS:
            rec["locked_until"] = now + LOCK_SECONDS
            return LOCK_SECONDS
        return 0


def login_register_success(email: str):
    with _attempts_lock:
        _attempts.pop(_attempt_key(email), None)


@app.post("/login")
def login(data: LoginRequest):
    # во время блокировки пароль вообще не проверяем
    left = login_lock_remaining(data.email)
    if left > 0:
        raise HTTPException(
            status_code=429,
            detail=f"Слишком много попыток входа. Повторите через {left} с",
            headers={"Retry-After": str(left)},
        )

    connection = None
    cursor = None

    try:
        connection = get_connection()
        cursor = connection.cursor(dictionary=True)
        cursor.execute("SELECT id, email, passwordHash, firstName, lastName, middleName, isActive, role FROM users WHERE email = %s", (data.email,))
        user = cursor.fetchone()

        if user is None or not password_hasher.verify(data.password, user["passwordHash"]):
            lock = login_register_failure(data.email)
            if lock:
                raise HTTPException(
                    status_code=401,
                    detail=f"Неверный Email или пароль. Вход заблокирован на {lock} с",
                    headers={"Retry-After": str(lock)},
                )
            raise HTTPException(status_code=401, detail="Неверный Email или пароль")
        login_register_success(data.email)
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
            "token": create_token(user["id"]),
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
#        raise HTTPException(status_code=500, detail="Ошибка базы данных")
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
#        raise HTTPException(status_code=500, detail="Ошибка базы данных")
#    finally:
#        cursor.close()
#        connection.close()
 




def create_token(user_id: str) -> str:
    payload = {"sub": user_id, "exp": datetime.now(timezone.utc) + timedelta(hours=12)}
    return jwt.encode(payload, SECRET_KEY, algorithm="HS256")


def get_current_user(creds: Optional[HTTPAuthorizationCredentials] = Depends(bearer)):
    """Любой вошедший активный пользователь. Кто это, определяем по токену входа."""
    if creds is None:
        raise HTTPException(status_code=401, detail="Требуется повторный вход")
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
    return user


def require_admin(user=Depends(get_current_user)):
    """Пускает только администратора. Роль берётся из БД, а не из токена."""
    if str(user["role"]) != str(ADMIN_ROLE):   # сравниваем как строки: в БД роль может быть и числом, и текстом
        raise HTTPException(status_code=403, detail="Недостаточно прав")
    return user

@app.get("/admin/users")
def admin_list_users(admin=Depends(require_admin)):
    connection = get_connection()
    cursor = connection.cursor(dictionary=True)
    try:
        cursor.execute(
            "SELECT id, email, firstName, middleName, lastName, role, isActive "
            "FROM users ORDER BY lastName, firstName"
        )
        users = cursor.fetchall()
        for u in users:
            u["isActive"] = bool(u["isActive"])
        return users
    except mysql.connector.Error:
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
    finally:
        cursor.close()
        connection.close()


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
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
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
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
    finally:
        cursor.close()
        connection.close()

# ---------- восстановление пароля по токену ----------
# Пароль приходит уже захешированным на стороне клиента (Argon2id): сервер видит только хеш.
# Принимаем строку формата $argon2id$v=19$m=...,t=...,p=...$соль$хеш с разумными параметрами.
HASH_RE = re.compile(
    r"^\$argon2id\$v=19\$m=(\d{1,7}),t=(\d{1,3}),p=(\d{1,3})\$[A-Za-z0-9+/]{16,64}\$[A-Za-z0-9+/]{32,128}$"
)


def token_state(cursor, token: str) -> str:
    """'ok' токен годится, 'missing' такого токена нет, 'used' уже использован."""
    cursor.execute("SELECT activity FROM change_password_tokens WHERE token = %s", (token,))
    row = cursor.fetchone()
    if row is None:
        return "missing"
    return "ok" if row["activity"] == 1 else "used"


def raise_if_bad_token(state: str):
    if state == "missing":
        raise HTTPException(status_code=404, detail="Токен не найден")
    if state == "used":
        raise HTTPException(status_code=409, detail="Этот токен уже использован")


class TokenCheckRequest(BaseModel):
    token: str


# Проверка токена: существует ли он и не использован ли уже. Ничего не меняет в БД
@app.post("/check_token")
def check_token(body: TokenCheckRequest):
    token = body.token.strip()
    if not TOKEN_RE.fullmatch(token):
        raise HTTPException(status_code=400, detail="Токен должен состоять из 15 латинских букв и цифр")

    connection = get_connection()
    cursor = connection.cursor(dictionary=True)
    try:
        raise_if_bad_token(token_state(cursor, token))
        return {"valid": True}
    except mysql.connector.Error as e:
        print(f"[check_token] ошибка БД: {e}")
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
    finally:
        cursor.close()
        connection.close()


class ChangePwdRequest(BaseModel):
    email: str
    token: str
    passwordHash: str      # хеш пароля, посчитанный приложением


# Смена пароля по токену. После успеха токен гасится (activity = 0)
@app.post("/change_pwd")
def change_pwd(body: ChangePwdRequest):
    email = body.email.strip()
    token = body.token.strip()
    new_hash = body.passwordHash.strip()

    if len(email) > 255 or not EMAIL_RE.match(email):
        raise HTTPException(status_code=400, detail="Некорректная почта")
    if not TOKEN_RE.fullmatch(token):
        raise HTTPException(status_code=400, detail="Токен должен состоять из 15 латинских букв и цифр")

    m = HASH_RE.match(new_hash)
    if (
        len(new_hash) > 255
        or m is None
        or not 19456 <= int(m.group(1)) <= 262144      # память, КиБ
        or not 2 <= int(m.group(2)) <= 10              # число проходов
        or not 1 <= int(m.group(3)) <= 8               # потоки
    ):
        raise HTTPException(status_code=400, detail="Пароль передан в неверном формате")

    connection = get_connection()
    cursor = connection.cursor(dictionary=True)
    try:
        # 1. Токен: проверяем первым, чтобы без действующего токена нельзя было узнавать, какие почты есть в системе
        raise_if_bad_token(token_state(cursor, token))

        # 2. Почта
        cursor.execute("SELECT id, isActive FROM users WHERE email = %s", (email,))
        user = cursor.fetchone()
        if user is None:
            raise HTTPException(status_code=404, detail="Пользователь с такой почтой не найден")
        if not user["isActive"]:
            raise HTTPException(status_code=403, detail="Учётная запись отключена. Обратитесь к администратору")

        # 3. Гасим токен одним атомарным запросом: сработает, только если он всё ещё активен
        cursor.execute(
            "UPDATE change_password_tokens SET activity = 0 WHERE token = %s AND activity = 1",
            (token,),
        )
        if cursor.rowcount == 0:
            connection.rollback()
            raise HTTPException(status_code=409, detail="Этот токен уже использован")

        # 4. Сохраняем новый хеш пароля
        cursor.execute(
            "UPDATE users SET passwordHash = %s, updatedAt = NOW() WHERE id = %s",
            (new_hash, user["id"]),
        )
        connection.commit()
        login_register_success(email)    # снимаем блокировку входа, если она была
        return {"success": True}
    except mysql.connector.Error as e:
        connection.rollback()
        print(f"[change_pwd] ошибка БД: {e}")
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
    finally:
        cursor.close()
        connection.close()


# =====================================================================
#  ЗАЯВКИ
# =====================================================================
from datetime import time as dtime   # (модуль time выше занят под блокировку входа)

# Список категорий для выпадающего списка (нужен вход, права не важны)
@app.get("/categories")
def list_categories(user=Depends(get_current_user)):
    connection = get_connection()
    cursor = connection.cursor(dictionary=True)
    try:
        cursor.execute(
            f"SELECT idcategories AS id, categoryName AS name FROM categories_of_requests ORDER BY idcategories"
        )
        return cursor.fetchall()
    except mysql.connector.Error as e:
        print(f"[categories] ошибка БД: {e}")
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
    finally:
        cursor.close()
        connection.close()


class RequestCreate(BaseModel):
    categoryId: int
    name: str
    date: datetime                    
    duration: int = 60                
    description: Optional[str] = None
    isSecret: bool = False

    
@app.post("/requests", status_code=201)
def create_request(body: RequestCreate, user=Depends(get_current_user)):
    name = body.name.strip()
    description = (body.description or "").strip() or None

    if not name:
        raise HTTPException(status_code=400, detail="Введите название заявки")
    if len(name) > 150:
        raise HTTPException(status_code=400, detail="Название: максимум 150 символов")
    if description and len(description) > 255:
        raise HTTPException(status_code=400, detail="Описание: максимум 255 символов")
    if body.date.weekday() >= 5:
        raise HTTPException(status_code=400, detail="Заявки на выходные дни не принимаются")
    if not (dtime(8, 0) <= body.date.time() <= dtime(17, 0)):
        raise HTTPException(status_code=400, detail="Время заявки: с 08:00 до 17:00")
    if not 15 <= body.duration <= 540:
        raise HTTPException(status_code=400, detail="Продолжительность: от 15 минут до 9 часов")
    if body.date + timedelta(minutes=body.duration) > body.date.replace(hour=17, minute=0, second=0, microsecond=0):
        raise HTTPException(status_code=400, detail="Мероприятие должно закончиться не позже 17:00")

    connection = get_connection()
    cursor = connection.cursor()
    try:
        cursor.execute(
            f"SELECT 1 FROM categories_of_requests WHERE idcategories = %s", (body.categoryId,)
        )
        if cursor.fetchone() is None:
            raise HTTPException(status_code=400, detail="Неизвестная категория")

        cursor.execute(
            f"""
            INSERT INTO requests
                (requestUser, requestDate, requestDuration, requestsCategory, requestName,
                 requestDescription, requestApprove, requestSecret)
            VALUES (%s, %s, %s, %s, %s, %s, 0, %s)
            """,
            (user["id"], body.date, body.duration, body.categoryId, name, description, 1 if body.isSecret else 0),
        )
        connection.commit()
        return {"success": True, "id": cursor.lastrowid}
    except mysql.connector.Error as e:
        connection.rollback()
        print(f"[requests] ошибка БД: {e}")
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
    finally:
        cursor.close()
        connection.close()


@app.get("/requests/my")
def list_my_requests(user=Depends(get_current_user)):
    connection = get_connection()
    cursor = connection.cursor(dictionary=True)
    try:
        cursor.execute(
            f"""
            SELECT r.id_Rrequests      AS id,
                   r.requestName       AS name,
                   r.requestDescription AS description,
                   r.requestDate       AS date,
                   r.requestDuration   AS duration,
                   r.requestsCategory  AS categoryId,
                   c.categoryName      AS categoryName,
                   r.requestApprove    AS isApproved,
                   r.requestSecret     AS isSecret
            FROM requests r
            LEFT JOIN categories_of_requests c ON c.idcategories = r.requestsCategory
            WHERE r.requestUser = %s
            ORDER BY r.requestDate DESC
            LIMIT 300
            """,
            (user["id"],),
        )
        rows = cursor.fetchall()
        for r in rows:
            r["isApproved"] = bool(r["isApproved"])
            r["isSecret"] = bool(r["isSecret"])
            r["categoryName"] = r["categoryName"] or "—"
        return rows
    except mysql.connector.Error as e:
        print(f"[requests/my] ошибка БД: {e}")
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
    finally:
        cursor.close()
        connection.close()

@app.get("/requests/visible")
def list_visible_requests(user=Depends(get_current_user)):
    connection = get_connection()
    cursor = connection.cursor(dictionary=True)
    try:
        cursor.execute(
            """
            SELECT r.id_Rrequests      AS id,
                   r.requestUser       AS ownerId,
                   r.requestName       AS name,
                   r.requestDescription AS description,
                   r.requestDate       AS date,
                   r.requestDuration   AS duration,
                   r.requestsCategory  AS categoryId,
                   c.categoryName      AS categoryName,
                   r.requestApprove    AS isApproved,
                   r.requestSecret     AS isSecret
            FROM requests r
            LEFT JOIN categories_of_requests c ON c.idcategories = r.requestsCategory
            WHERE r.requestUser = %s OR r.requestApprove = 1
            ORDER BY r.requestDate DESC
            LIMIT 1000
            """,
            (user["id"],),
        )
        rows = cursor.fetchall()
        result = []
        for r in rows:
            mine = str(r.pop("ownerId")) == str(user["id"])
            r["isMine"] = mine
            r["isApproved"] = bool(r["isApproved"])
            r["isSecret"] = bool(r["isSecret"])
            r["categoryName"] = r["categoryName"] or "\u2014"

            if not mine and r["isSecret"]:
                r["name"] = "Занято"
                r["description"] = None
                r["categoryId"] = 0
                r["categoryName"] = "\u2014"
            result.append(r)
        return result
    except mysql.connector.Error as e:
        print(f"[requests/visible] ошибка БД: {e}")
        raise HTTPException(status_code=500, detail="Ошибка базы данных")
    finally:
        cursor.close()
        connection.close()