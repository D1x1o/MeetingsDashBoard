import subprocess
import sys
from pathlib import Path

BASE_DIR = Path(__file__).resolve().parent
try:

    
    #этап1: устанавливаем uvicorn и fastapi
    subprocess.run(["pip", "install", "uvicorn", "fastapi"], capture_output=True, text=True, timeout=30)
    print("Этап 1: Uvicorn и FastApi установлены")
except subprocess.CalledProcessError as e:
    print(f"Ошибка {e.returncode}")

try:
    #этап2
    UVI = subprocess.run([sys.executable, "-m","uvicorn", "main:app", "--host", "0.0.0.0", "--port", "8000", "--reload"], cwd=BASE_DIR,)
except KeyboardInterrupt:
    print("Сервер остановлен")