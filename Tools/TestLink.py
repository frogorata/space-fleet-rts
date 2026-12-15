"""Loopback-only test link for RoomChecks. Simulate a constrained UDP path."""
import heapq
import random
import select
import socket
import time

host = ('127.0.0.1', 24732)
rng = random.Random(37)
start = last = time.monotonic()
sent = large = lost = peak = 0
clients, pending = {}, []
with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as front:
    front.bind(('127.0.0.1', 30889))
    while time.monotonic() - start < 90 and time.monotonic() - last < 6:
        now = time.monotonic()
        while pending and pending[0][0] <= now:
            _, _, sock, data, dest = heapq.heappop(pending)
            sock.sendto(data, dest)
        ready, _, _ = select.select([front, *clients.values()], [], [], .01)
        for sock in ready:
            try:
                body, address = sock.recvfrom(65535)
            except ConnectionResetError:
                continue
            last = time.monotonic()
            if sock is front:
                if address[0] != '127.0.0.1':
                    continue
                if address not in clients:
                    upstream = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
                    upstream.bind(('127.0.0.1', 0))
                    upstream.connect(host)
                    clients[address] = upstream
                target, dest = clients[address], host
            else:
                target, dest = front, next(k for k, v in clients.items() if v is sock)
            peak = max(peak, len(body))
            if len(body) > 1250:
                large += 1
            elif now-start > 8 and rng.random() < .08:
                lost += 1
            else:
                sent += 1
                heapq.heappush(pending,(now+rng.uniform(.045,.105),sent,target,body,dest))
print(f'forwarded={sent} oversized={large} dropped={lost} largest={peak}')
