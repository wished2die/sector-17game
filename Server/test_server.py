import asyncio
import os
import secrets
import struct
import tempfile
import unittest

from aiohttp import WSMsgType
from aiohttp.test_utils import TestClient,TestServer
from accounts import Accounts,Problem
from relay import Hub,PACK,OPEN,CLOSE,DATA,KICK
from service import BASE,make_app


class API(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.tmp=tempfile.TemporaryDirectory()
        self.path=os.path.join(self.tmp.name,"test.sqlite")
        self.c=TestClient(TestServer(make_app(self.path)))
        await self.c.start_server()

    async def asyncTearDown(self):
        await self.c.close()
        self.tmp.cleanup()

    async def req(self,path,token=None,data=None,status=200):
        h={"Authorization":"Bearer "+token} if token else {}
        res=await self.c.request("GET" if data is None else "POST",BASE+path,json=data,headers=h)
        payload=await res.json()
        self.assertEqual(res.status,status, (path,payload))
        res.release()
        return payload

    async def profile(self,nick):
        token=secrets.token_urlsafe(32)
        p=await self.req("/register",data={"nick":nick,"token":token})
        self.assertEqual(len(p["id"]),10)
        return p["id"],token

    async def link(self,a,b):
        await self.req("/friends/request",a[1],{"id":b[0]})
        await self.req("/friends/accept",b[1],{"id":a[0]})

    async def sock(self,t):
        return await self.c.ws_connect(BASE+"/play",headers={"Authorization":"Bearer "+t})

    async def receive(self,ws):
        m=await asyncio.wait_for(ws.receive(),3)
        self.assertEqual(m.type,WSMsgType.BINARY)
        return m.data

    async def test_bad_json_excessive_depth_is_client_error(self):
        data=b'{"nested":'+b'['*1100+b'0'+b']'*1100+b'}'
        self.assertLess(len(data),4096)
        # The deployment uses CPython 3.10; newer C decoders have a different
        # recursion limit. Force the standard-library Python scanner to exercise
        # the same documented RecursionError path on newer local interpreters.
        import json
        from unittest.mock import patch
        decoder=json.JSONDecoder()
        decoder.scan_once=json.scanner.py_make_scanner(decoder)
        with patch("service.json.loads",side_effect=decoder.decode):
            res=await self.c.post(BASE+"/register",data=data,headers={"Content-Type":"application/json"})
        self.assertEqual(res.status,400)
        self.assertEqual(await res.json(),{"error":"bad_json"})
        res.release()
        await self.profile("Still available")

    async def test_social_persistence_and_decline(self):
        a,b=await self.profile("A"),await self.profile("Б")
        await self.req("/state",status=401)
        again=await self.req("/register",data={"nick":"A","token":a[1]})
        self.assertEqual(a[0],again["id"])
        await self.req("/friends/request",a[1],{"id":b[0]})
        self.assertEqual((await self.req("/state",b[1]))["incoming"][0]["id"],a[0])
        await self.req("/friends/decline",b[1],{"id":a[0]})
        self.assertFalse((await self.req("/state",a[1]))["outgoing"])
        await self.link(a,b)
        db=Accounts(self.path)
        self.assertTrue(db.friends(a[0],b[0]))
        self.assertEqual(db.auth(a[1])[0],a[0])
        self.assertNotEqual(db.db.execute("SELECT digest FROM person WHERE id=?",(a[0],)).fetchone()[0],a[1].encode())
        db.db.close()

    async def test_real_ws_private_voice_and_revoke(self):
        a,b,outsider=await self.profile("A"),await self.profile("B"),await self.profile("C")
        await self.link(a,b)
        room=await self.req("/rooms",a[1],{"mode":"private"})
        host=await self.sock(room["ticket"])
        await self.req("/rooms/join",outsider[1],{"room":room["room"]},403)
        await self.req("/rooms/join",b[1],{"room":room["room"]},403)
        await self.req("/rooms/invite",a[1],{"id":b[0]})
        self.assertEqual((await self.req("/state",b[1]))["invites"][0]["room"],room["room"])
        join=await self.req("/rooms/join",b[1],{"room":room["room"]})
        guest=await self.sock(join["ticket"])
        kind,ch=PACK.unpack(await self.receive(host)); self.assertEqual(kind,OPEN)
        self.assertGreater(ch,0)
        frame=struct.pack("<HB",163,7)+bytes(162)
        await guest.send_bytes(PACK.pack(DATA,0)+frame)
        self.assertEqual(await self.receive(host),PACK.pack(DATA,ch)+frame)
        await host.send_bytes(PACK.pack(DATA,ch)+frame)
        self.assertEqual(await self.receive(guest),PACK.pack(DATA,0)+frame)
        result=await self.c.get(BASE+"/play",headers={"Authorization":"Bearer "+join["ticket"],"Connection":"Upgrade","Upgrade":"websocket","Sec-WebSocket-Version":"13","Sec-WebSocket-Key":"dGhlIHNhbXBsZSBub25jZQ=="})
        self.assertEqual(result.status,401);await result.read()
        await self.req("/friends/remove",a[1],{"id":b[0]})
        self.assertEqual(await self.receive(host),PACK.pack(CLOSE,ch))
        self.assertIn((await guest.receive(timeout=4)).type,(WSMsgType.CLOSE,WSMsgType.CLOSED))
        await guest.close();await host.close()

    async def test_cap_host_exit_and_members(self):
        a=await self.profile("Host")
        guests=[await self.profile("Peer"+str(i)) for i in range(5)]
        room=await self.req("/rooms",a[1],{})
        host=await self.sock(room["ticket"])
        wires=[]
        for i,b in enumerate(guests):
            await self.link(a,b)
            self.assertEqual((await self.req("/state",b[1]))["friends"][0]["room"],room["room"])
            j=await self.req("/rooms/join",b[1],{"room":room["room"]},409 if i==4 else 200)
            if i<4:
                wires.append(await self.sock(j["ticket"]))
                self.assertEqual(PACK.unpack(await self.receive(host))[0],OPEN)
        await host.close()
        for g in wires:
            self.assertIn((await g.receive(timeout=4)).type,(WSMsgType.CLOSE,WSMsgType.CLOSED))
            await g.close()

    async def test_host_can_eject_and_close_normal_room(self):
        a,b=await self.profile("A"),await self.profile("B")
        await self.link(a,b)
        r=await self.req("/rooms",a[1],{}); h=await self.sock(r["ticket"])
        j=await self.req("/rooms/join",b[1],{"room":r["room"]});g=await self.sock(j["ticket"])
        k,ch=PACK.unpack(await self.receive(h));self.assertEqual(k,OPEN)
        await h.send_bytes(PACK.pack(KICK,ch))
        self.assertEqual(await self.receive(h),PACK.pack(CLOSE,ch))
        await g.close()
        await self.req("/rooms/leave",a[1],{})
        self.assertIn((await h.receive(timeout=4)).type,(WSMsgType.CLOSE,WSMsgType.CLOSED))
        await h.close()

    def test_voice_budget_for_full_room(self):
        from relay import Budget, HOST_FRAMES_RATE, HOST_FRAMES_BURST
        budget=Budget()
        for _ in range(4*4*50 + 4*12 + 45):
            budget.take("host",HOST_FRAMES_RATE,HOST_FRAMES_BURST)
        self.assertGreaterEqual(HOST_FRAMES_RATE,4*4*50 + 4*12 + 45)
        self.assertLessEqual(HOST_FRAMES_BURST,1500)

    async def test_old_seat_cannot_close_rejoined_member(self):
        a=Accounts(":memory:"); h=Hub(a)
        v=h.create("OWNER","friends");old,s=h.claim(v["ticket"]);h.drop("OWNER")
        new=h.create("OWNER","friends");r,fresh=h.claim(new["ticket"])
        class FailedWS:
            async def send_bytes(self,data):
                raise ConnectionError()
        failed=FailedWS();s.ws=failed;s.queue.put_nowait(b"stale")
        await h.writer(old,s,failed)
        self.assertTrue(h.owns(r,fresh));self.assertFalse(h.owns(old,s))
        h.route(old,s,b"stale");self.assertTrue(h.owns(r,fresh))
        a.db.close()

    def test_expired_ticket_frees_unpublished_room(self):
        a=Accounts(":memory:"); h=Hub(a)
        r=h.create("OWNER","friends")
        h.rooms[r["room"]].seats["OWNER"].deadline=0
        h.prune()
        self.assertFalse(h.rooms or h.membership or h.tickets)
        a.db.close()


if __name__=="__main__":
    unittest.main(verbosity=2)
