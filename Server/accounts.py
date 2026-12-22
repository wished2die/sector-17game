"""Only durable data: public friend ID, display name, bearer digest and friendships."""
import hashlib
import hmac
import re
import secrets
import sqlite3
import unicodedata

KEY = re.compile(r"[A-Za-z0-9_-]{43}\Z")
ID = re.compile(r"[A-Z2-9]{10}\Z")
ALPHABET = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"


class Problem(Exception):
    def __init__(self, status, code):
        self.status, self.code = status, code


def check(ok, status=400, code="invalid_request"):
    if not ok:
        raise Problem(status, code)


def token_hash(token):
    check(isinstance(token, str) and KEY.fullmatch(token), 401, "bad_token")
    return hashlib.sha256(token.encode("ascii")).digest()


class Accounts:
    def __init__(self, path):
        self.db = sqlite3.connect(path)
        self.db.execute("PRAGMA journal_mode=WAL")
        self.db.execute("PRAGMA foreign_keys=ON")
        self.db.executescript("""
        CREATE TABLE IF NOT EXISTS person(id TEXT PRIMARY KEY, nick TEXT NOT NULL, digest BLOB NOT NULL UNIQUE);
        CREATE TABLE IF NOT EXISTS connection(a TEXT NOT NULL REFERENCES person(id), b TEXT NOT NULL REFERENCES person(id),
          asker TEXT NOT NULL, accepted INTEGER NOT NULL, PRIMARY KEY(a,b), CHECK(a<b));
        CREATE INDEX IF NOT EXISTS edge_b ON connection(b);
        """)

    def register(self, nick, token):
        digest = token_hash(token)
        check(isinstance(nick, str), 400, "bad_nick")
        nick = unicodedata.normalize("NFC", nick).strip()
        check(1 <= len(nick) <= 24 and all(unicodedata.category(c)[0] in "LMN" or c in " ._-" for c in nick), 400, "bad_nick")
        row = self.db.execute("SELECT id,nick,digest FROM person WHERE digest=?", (digest,)).fetchone()
        if row and hmac.compare_digest(row[2], digest):
            return {"id": row[0], "nick": row[1]}
        check(self.db.execute("SELECT COUNT(*) FROM person").fetchone()[0] < 100000, 503, "profile_limit")
        for _ in range(5):
            ident = "".join(secrets.choice(ALPHABET) for _ in range(10))
            with self.db:
                if self.db.execute("INSERT OR IGNORE INTO person VALUES(?,?,?)", (ident, nick, digest)).rowcount:
                    return {"id": ident, "nick": nick}
        raise Problem(503, "busy")

    def auth(self, token):
        digest = token_hash(token)
        row = self.db.execute("SELECT id,nick,digest FROM person WHERE digest=?", (digest,)).fetchone()
        check(row and hmac.compare_digest(row[2], digest), 401, "bad_token")
        return row[0], row[1]

    def edge(self, u, v):
        return self.db.execute("SELECT asker,accepted FROM connection WHERE a=? AND b=?", sorted((u,v))).fetchone()

    def friends(self, u, v):
        e = self.edge(u,v)
        return bool(e and e[1])

    def social(self, u, act, v):
        check(isinstance(v, str) and ID.fullmatch(v) and v != u)
        check(self.db.execute("SELECT 1 FROM person WHERE id=?", (v,)).fetchone(), 404, "not_found")
        a,b = sorted((u,v))
        e = self.edge(u,v)
        with self.db:
            if act == "request":
                if e and e[0] == u and not e[1]:
                    return
                check(not e, 409, "already_related")
                for person in (u,v):
                    count = self.db.execute("SELECT COUNT(*) FROM connection WHERE a=? OR b=?", (person,person)).fetchone()[0]
                    check(count < 96, 429, "friend_limit")
                self.db.execute("INSERT INTO connection VALUES(?,?,?,0)", (a,b,u))
            elif act == "accept":
                check(e and not e[1] and e[0] == v, 409, "no_request")
                self.db.execute("UPDATE connection SET accepted=1 WHERE a=? AND b=?", (a,b))
            elif act == "decline":
                check(e and not e[1], 409, "no_request")
                self.db.execute("DELETE FROM connection WHERE a=? AND b=?", (a,b))
            elif act == "remove":
                check(e and e[1], 409, "not_friends")
                self.db.execute("DELETE FROM connection WHERE a=? AND b=?", (a,b))
            else:
                raise Problem(404, "not_found")

    def people(self, u):
        return self.db.execute("""SELECT p.id,p.nick,e.asker,e.accepted FROM connection e
          JOIN person p ON p.id=CASE WHEN e.a=? THEN e.b ELSE e.a END
          WHERE e.a=? OR e.b=? ORDER BY p.nick,p.id""",(u,u,u)).fetchall()
