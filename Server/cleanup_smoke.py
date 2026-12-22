"""Local operator command. Only exact synthetic S17Test- IDs, never a public endpoint."""
import argparse
import re
import sqlite3

p=argparse.ArgumentParser()
p.add_argument("--db", required=True)
p.add_argument("ids",nargs="+")
a=p.parse_args()
assert 1<=len(a.ids)<=6 and all(re.fullmatch(r"[A-Z2-9]{10}",x) for x in a.ids)
db=sqlite3.connect(a.db)
with db:
    for x in a.ids:
        row=db.execute("SELECT nick FROM person WHERE id=?",(x,)).fetchone()
        if row is None or not row[0].startswith("S17Test-"):
            raise SystemExit("Stopped: not an exact named test profile.")
    for x in a.ids:
        db.execute("DELETE FROM connection WHERE a=? OR b=?",(x,x))
        db.execute("DELETE FROM person WHERE id=?",(x,))
print("Removed only named synthetic test profiles:",len(a.ids))
db.close()
