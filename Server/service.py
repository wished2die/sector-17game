"""Sector 17 REST and WebSocket endpoint. TLS termination is the pinned deployment's Nginx."""
import asyncio
import contextlib
import json
import logging
import os

from aiohttp import web
from accounts import Accounts, Problem, check
from relay import Hub

BASE = "/sector17-api/v1"


def bearer(req):
    auth=req.headers.get("Authorization","")
    check(auth.startswith("Bearer ") and len(auth)<=100,401,"not_authenticated")
    return auth[7:]


async def body(req):
    check(req.content_type=="application/json",415,"json_required")
    try:
        data=json.loads((await req.read()).decode("utf-8"))
    except (UnicodeError, ValueError, RecursionError):
        raise Problem(400,"bad_json")
    check(type(data) is dict)
    return data


def make_app(dbpath):
    h=Hub(Accounts(dbpath))
    def out(value,status=200):
        return web.json_response(value,status=status,headers={"Cache-Control":"no-store","X-Content-Type-Options":"nosniff"})

    @web.middleware
    async def guard(req,handler):
        try:
            check(not req.query_string,400,"query_not_allowed")
            # Backend only binds loopback and Nginx overwrites this header. Ephemeral keyed hash, never logged.
            peer=hash(req.headers.get("X-Real-IP",req.remote or "local"))
            h.budget.take(("ip",peer),15,100)
            req["bucket"]=peer
            return await handler(req)
        except Problem as ex:
            return out({"error":ex.code},ex.status)
        except web.HTTPException as ex:
            return out({"error":"not_found" if ex.status==404 else "http_error"},ex.status)

    app=web.Application(client_max_size=4096,middlewares=[guard])

    def identity(req):
        u,n=h.accounts.auth(bearer(req))
        h.budget.take(("user",u),8,48)
        h.present(u)
        return u,n

    async def register(req):
        h.budget.take(("register",req["bucket"]),1/15,8)
        d=await body(req)
        p=h.accounts.register(d.get("nick"),d.get("token"))
        h.present(p["id"])
        return out(p)

    async def state(req):
        u,n=identity(req)
        return out(h.state(u,n))

    async def social(req):
        u,_=identity(req)
        h.budget.take(("social",u),0.7,12)
        d=await body(req)
        v=d.get("id")
        action=req.match_info["act"]
        h.accounts.social(u,action,v)
        if action=="remove":
            h.revoke(u,v)
        return out({"ok":True})

    async def rooms(req):
        u,_=identity(req)
        h.budget.take(("rooms",u),1,12)
        d=await body(req)
        a=req.match_info.get("op","create")
        if a=="create":
            return out(h.create(u,d.get("mode","friends")))
        if a=="join":
            return out(h.join(u,d.get("room")))
        if a=="invite":
            h.invite(u,d.get("id"))
        elif a=="leave":
            h.drop(u)
        else:
            raise Problem(404,"not_found")
        return out({"ok":True})

    async def play(req):
        return await h.play(req,bearer(req))

    async def health(req):
        return out({"service":"sector17-online","version":1,"ok":True})

    async def lifecycle(_app):
        async def reap():
            while True:
                await asyncio.sleep(5)
                h.prune()
        task=asyncio.create_task(reap())
        yield
        task.cancel()
        with contextlib.suppress(asyncio.CancelledError):
            await task
        for u in list(h.membership):
            h.drop(u)
        h.accounts.db.close()

    app.cleanup_ctx.append(lifecycle)
    app.router.add_get(BASE+"/health",health)
    app.router.add_post(BASE+"/register",register)
    app.router.add_get(BASE+"/state",state)
    app.router.add_post(BASE+"/friends/{act:request|accept|decline|remove}",social)
    app.router.add_post(BASE+"/rooms",rooms)
    app.router.add_post(BASE+"/rooms/{op:join|leave|invite}",rooms)
    app.router.add_get(BASE+"/play",play)
    return app


if __name__=="__main__":
    # No access log, no request/header/body logging or third-party analytics.
    logging.getLogger("aiohttp.access").disabled=True
    web.run_app(make_app(os.environ.get("SECTOR17_DB","/var/lib/sector17-online/profiles.sqlite3")),
        host="127.0.0.1",port=28741,access_log=None,print=None,shutdown_timeout=5)
