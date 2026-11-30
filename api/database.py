import os
import json
import mysql.connector

APPDATA = os.getenv("APPDATA") 
CONFIG_PATH = os.path.join(APPDATA, "MeetingsDashBoard")
CONFIG_FILE = os.path.join(CONFIG_PATH, "config.json")

def get_connection():
    with open(CONFIG_FILE, "r", encoding="utf-8") as file:
        config = json.load(file)

    return mysql.connector.connect(
        host=config["host"],
        user=config["user"],
        password=config["password"],
        database=config["database"]
    )