"""يصدّر الأصناف المحفوظة في قاعدتك (الحية) إلى dbrows/ لاختبار ترحيلها.
الاستعمال:  python export_db_rows.py "المسار/gcsar_cultivars.db"
"""
import sqlite3, sys, os
db = sys.argv[1]
os.makedirs("dbrows", exist_ok=True)
for f in os.listdir("dbrows"):
    if f.endswith(".json"): os.remove(os.path.join("dbrows", f))
rows = sqlite3.connect(db).execute("SELECT Id, CultivarName, ParametersJson FROM CropCultivars").fetchall()
for rid, name, js in rows:
    open(os.path.join("dbrows", f"{rid:03d}.json"), "w", encoding="utf-8").write(js)
    print(rid, name)
print(len(rows), "صنفاً صُدِّر")
