"""One process, game rooms in RAM. No arbitrary network targets and no stored game/voice traffic."""
import asyncio
import contextlib
import secrets
import struct
import time
from collections import deque

from aiohttp import WSMsgType, web
from accounts import check, Problem

now = time.monotonic
MAX_GAME = 16384
# Four outbound channels can carry four nearby voices each, plus poses and normal gameplay.
HOST_FRAMES_RATE, HOST_FRAMES_BURST = 1100, 1400
PACK = struct.Struct("<BI")
OPEN, CLOSE, DATA, KICK = 1, 2, 3, 4


class Budget:
    def __init__(self):
        self.items = {}

    def take(self, key, per_second, burst, amount=1):
        t = now()
        if key not in self.items:
            if len(self.items) >= 32768:
                raise Problem(429, "slow_down")
            left, last = burst, t
        else:
            left, last = self.items[key]
        left = min(burst, left+(t-last)*per_second)
        self.items[key] = (max(0,left-amount), t)
        check(left >= amount, 429, "slow_down")

    def prune(self):
        cutoff = now()-1800
        self.items = {k:v for k,v in self.items.items() if v[1]>cutoff}


class Seat:
    def __init__(self, uid, channel):
        self.uid, self.channel = uid, channel
        self.ws = None
        self.deadline = now()+25
        self.queue = asyncio.Queue(128)
        self.bytes = 0


class Room:
    def __init__(self, host, mode):
        self.id = secrets.token_urlsafe(15)
        self.host = host
        self.mode = mode
        self.seats = {host: Seat(host,0)}
        self.next_channel = 1
        self.invites = set()


class Hub:
    def __init__(self, accounts):
        self.accounts = accounts
        self.rooms, self.membership, self.tickets, self.seen = {}, {}, {}, {}
        self.budget = Budget()
        self.counters = 0

    def present(self, who):
        self.seen[who] = now()

    def online(self, who):
        return now()-self.seen.get(who,-999) < 70 or who in self.membership

    def state(self, u, nick):
        self.present(u)
        result = dict(id=u,nick=nick,friends=[],incoming=[],outgoing=[],invites=[])
        for other, name, asker, accepted in self.accounts.people(u):
            cat = "friends" if accepted else "outgoing" if asker==u else "incoming"
            r = self.rooms.get(self.membership.get(other))
            visible = accepted and r and r.host == other and r.seats[other].ws and (r.mode=="friends" or u in r.invites)
            person=dict(id=other,nick=name,online=bool(accepted and self.online(other)),room=r.id if visible else "")
            result[cat].append(person)
            if visible and u in r.invites:
                result["invites"].append(person)
        return result

    def ticket(self,r,s):
        ticket = secrets.token_urlsafe(32)
        self.tickets[ticket] = (r,s,s.deadline)
        return dict(room=r.id,ticket=ticket)

    def create(self,u,mode):
        check(isinstance(mode,str) and mode in ("friends","private"))
        check(u not in self.membership,409,"already_in_room")
        check(len(self.rooms)<160,503,"rooms_full")
        r=Room(u,mode)
        self.rooms[r.id]=r
        self.membership[u]=r.id
        return self.ticket(r,r.seats[u])

    def invite(self,u,v):
        r=self.rooms.get(self.membership.get(u))
        check(r and r.host==u and r.seats[u].ws is not None,403,"not_host")
        check(isinstance(v,str) and self.accounts.friends(u,v),403,"not_friends")
        r.invites.add(v)

    def join(self,u,rid):
        check(isinstance(rid,str) and len(rid)<=40)
        r=self.rooms.get(rid)
        check(r and r.seats[r.host].ws is not None and self.accounts.friends(u,r.host)
              and (r.mode=="friends" or u in r.invites),403,"room_unavailable")
        check(u not in self.membership,409,"already_in_room")
        check(len(r.seats)<5,409,"room_full")
        s=Seat(u,r.next_channel)
        r.next_channel += 1
        r.seats[u]=s
        self.membership[u]=r.id
        return self.ticket(r,s)

    def enqueue(self,s,data):
        if not s or s.ws is None:
            return False
        if s.queue.full() or s.bytes+len(data)>196608:
            self.drop(s.uid)
            return False
        s.bytes+=len(data)
        s.queue.put_nowait(data)
        return True

    def drop(self,u):
        rid=self.membership.pop(u,None)
        r=self.rooms.get(rid)
        if not r:
            return
        s=r.seats.pop(u,None)
        if not s:
            return
        for key,(tr,ts,_) in list(self.tickets.items()):
            if tr is r and ts is s:
                del self.tickets[key]
        old_ws,s.ws=s.ws,None
        if old_ws is not None:
            asyncio.create_task(self.close_ws(old_ws))
        if u==r.host:
            self.rooms.pop(r.id,None)
            for member,guest in list(r.seats.items()):
                self.membership.pop(member,None)
                old_guest_ws,guest.ws=guest.ws,None
                if old_guest_ws is not None:
                    asyncio.create_task(self.close_ws(old_guest_ws))
            self.tickets={key:v for key,v in self.tickets.items() if v[0] is not r}
            r.seats.clear()
        elif old_ws is not None:
            self.enqueue(r.seats.get(r.host),PACK.pack(CLOSE,s.channel))

    @staticmethod
    async def close_ws(ws):
        with contextlib.suppress(Exception):
            await asyncio.wait_for(ws.close(),3)

    def revoke(self,u,v):
        for host,guest in ((u,v),(v,u)):
            r=self.rooms.get(self.membership.get(host))
            if r and r.host==host:
                r.invites.discard(guest)
                if guest in r.seats:
                    self.drop(guest)

    def prune(self):
        t=now()
        for r in list(self.rooms.values()):
            for u,s in list(r.seats.items()):
                if s.ws is None and s.deadline<=t:
                    self.drop(u)
        self.seen={u:v for u,v in self.seen.items() if t-v<90}
        self.budget.prune()

    def claim(self,token):
        rec=self.tickets.pop(token,None)
        check(rec and now()<rec[2],401,"invalid_ticket")
        r,s,_=rec
        check(self.rooms.get(r.id) is r and r.seats.get(s.uid) is s and s.ws is None,401,"invalid_ticket")
        return r,s

    def owns(self,r,s):
        return self.rooms.get(r.id) is r and self.membership.get(s.uid)==r.id and r.seats.get(s.uid) is s

    async def writer(self,r,s,ws):
        try:
            while True:
                data=await s.queue.get()
                s.bytes-=len(data)
                await asyncio.wait_for(ws.send_bytes(data),4)
        except (ConnectionError,asyncio.TimeoutError,RuntimeError):
            if s.ws is ws and self.owns(r,s):
                self.drop(s.uid)

    def route(self,r,s,buf):
        if not self.owns(r,s) or s.ws is None:
            return
        check(len(buf)>=5)
        k,ch=PACK.unpack_from(buf)
        if s.uid==r.host:
            dest=next((x for x in r.seats.values() if x.channel==ch and ch!=0),None)
            if k==KICK:
                check(len(buf)==5)
                if dest:
                    self.drop(dest.uid)
                return
        else:
            check(ch==0 and k==DATA)
            dest=r.seats.get(r.host)
        check(k==DATA and 8<=len(buf)<=MAX_GAME+7)
        size=int.from_bytes(buf[5:7],"little")
        check(1<=size<=MAX_GAME and len(buf)==size+7 and 1<=buf[7]<=11)
        if dest and dest.ws is not None:
            self.enqueue(dest,PACK.pack(DATA,0 if s.uid==r.host else s.channel)+buf[5:])

    async def play(self,request,token):
        ws=web.WebSocketResponse(max_msg_size=MAX_GAME+7,compress=False,heartbeat=20,timeout=3)
        check(ws.can_prepare(request).ok)
        r,s=self.claim(token)
        try:
            await ws.prepare(request)
            if not self.owns(r,s):
                await self.close_ws(ws)
                return ws
            s.ws=ws
            self.present(s.uid)
            if s.uid!=r.host:
                r.invites.discard(s.uid)
                self.enqueue(r.seats.get(r.host),PACK.pack(OPEN,s.channel))
            sender=asyncio.create_task(self.writer(r,s,ws))
            try:
                async for msg in ws:
                    if msg.type!=WSMsgType.BINARY:
                        break
                    try:
                        self.budget.take(("frame",s.uid),HOST_FRAMES_RATE if s.uid==r.host else 160,HOST_FRAMES_BURST if s.uid==r.host else 240)
                        self.budget.take(("bytes",s.uid),400000 if s.uid==r.host else 100000,524288,len(msg.data))
                        self.route(r,s,msg.data)
                    except Problem:
                        break
            finally:
                sender.cancel()
                with contextlib.suppress(asyncio.CancelledError):
                    await sender
        finally:
            if self.owns(r,s):
                self.drop(s.uid)
            await self.close_ws(ws)
        return ws
