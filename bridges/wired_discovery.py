"""Bounded Ethernet-first selection on explicit connection; no OS config writes.

The C# shell supplies a fresh physical-link IPv4 inventory only on operator
Connect/Start. Read-only probes identify the selected robot before authentication
or control. A cable/route does not establish the absence of a switch/router.
"""
from concurrent.futures import ThreadPoolExecutor, wait
from contextlib import ExitStack
from dataclasses import dataclass
import ipaddress
import secrets
import selectors
import socket
import struct
import threading
import time


REACHY_DIRECT_ADDRESS = '169.254.42.1'
REACHY_DIRECT_TCP_SECONDS = 4.0
MDNS_PORT = 5353
REACHY_MDNS_QUESTION = b'\x06reachy\x05local\x00\x00\x01\x00\x01'


class NetworkSelectionError(Exception):
    pass


def route_source(host,port):
    with socket.socket(socket.AF_INET,socket.SOCK_DGRAM) as sock:
        sock.connect((host,port))  # Route selection only; sends no payload.
        return sock.getsockname()[0]


def tcp_open(host,port,source,timeout=.2):
    try:
        with socket.socket(socket.AF_INET,socket.SOCK_STREAM) as sock:
            sock.settimeout(timeout);sock.bind((source,0));sock.connect((host,port))
            return True
    except OSError:
        return False


@dataclass(frozen=True)
class Selection:
    endpoint: str
    source: str = ''
    port: int = 0
    route: object = route_source

    def ensure(self):
        if self.source:
            host=self.endpoint.rsplit(':',1)[0] if ':' in self.endpoint else self.endpoint
            try:
                if self.route(host,self.port)!=self.source:
                    raise NetworkSelectionError('Selected Ethernet route changed; end the session and reconnect explicitly.')
            except OSError:
                raise NetworkSelectionError('Selected Ethernet route is unavailable; no automatic network switch.') from None


def ipv4(text):
    try:
        value=ipaddress.IPv4Address(text)
        local=value.is_link_local or any(value in ipaddress.IPv4Network(network) for network in ('10.0.0.0/8','172.16.0.0/12','192.168.0.0/16'))
        return value if local and not (value.is_loopback or value.is_multicast or value.is_unspecified) else None
    except (ValueError,TypeError):
        return None


def split_endpoint(text,robot):
    if not isinstance(text,str) or len(text)>256:
        return None,None
    parts=text.split(':')
    host=ipv4(parts[0])
    try:port=int(parts[1]) if len(parts)==2 else None
    except ValueError:return None,None
    if len(parts)>2 or port is not None and not 1<=port<=65535:
        return None,None
    return host,port if robot=='reachy' else 443


def reachy_mdns_peers(interfaces, stop, seconds):
    """Collect IPv4 responders as hints; the TCP route and Reachy API verify them."""
    peers = {}
    deadline = time.monotonic() + seconds
    query_id = secrets.randbits(16)
    query = struct.pack('!6H', query_id, 0, 1, 0, 0, 0) + REACHY_MDNS_QUESTION
    with ExitStack() as sockets, selectors.SelectSelector() as ready:
        for row in interfaces[:16]:
            source = row.get('address') if isinstance(row, dict) else None
            if stop.is_set() or time.monotonic() >= deadline:
                break
            if not isinstance(source, str) or ipv4(source) is None or source in peers:
                continue
            peers[source] = set()
            try:
                sock = sockets.enter_context(socket.socket(socket.AF_INET, socket.SOCK_DGRAM))
                sock.setblocking(False)
                sock.bind((source, 0))
                sock.setsockopt(socket.IPPROTO_IP, socket.IP_MULTICAST_IF, socket.inet_aton(source))
                sock.sendto(query, ('224.0.0.251', MDNS_PORT))
                ready.register(sock, selectors.EVENT_READ, source)
            except OSError:
                continue
        while ready.get_map() and not stop.is_set():
            remaining = deadline - time.monotonic()
            if remaining <= 0:
                break
            try:
                readable = ready.select(min(.05, remaining))
            except OSError:
                break
            for key, _ in readable:
                try:
                    packet, (host, port) = key.fileobj.recvfrom(2048)
                except OSError:
                    continue
                if port != MDNS_PORT or len(packet) < 12 + len(REACHY_MDNS_QUESTION):
                    continue
                reply_id, flags, questions, answers = struct.unpack_from('!4H', packet)
                # RFC 6762 section 6.7: an ephemeral sender receives a unicast
                # response echoing the transaction ID and question.
                if (reply_id == query_id and flags & 0xFA0F == 0x8000 and questions == 1 and answers
                        and packet[12:12 + len(REACHY_MDNS_QUESTION)].lower() == REACHY_MDNS_QUESTION):
                    peers[key.data].add(host)
                    if len(peers[key.data]) == 16:
                        ready.unregister(key.fileobj)
    return {source: sorted(hosts) for source, hosts in peers.items()}


def candidates(robot,saved,plan,named_peers=None):
    explicit=plan.get('ethernet_host','')
    if not isinstance(explicit,str):
        raise NetworkSelectionError('Ethernet endpoint must be an IPv4 address (with optional Reachy service port).')
    preferred,preferred_port=split_endpoint(explicit,robot) if explicit else (None,None)
    if explicit and preferred is None:
        raise NetworkSelectionError('Enter a valid Ethernet IPv4 endpoint, or leave it blank for discovery.')
    configured,configured_port=split_endpoint(saved,robot)
    hints=[preferred] if explicit else [ipv4(REACHY_DIRECT_ADDRESS if robot=='reachy' else '10.0.0.3'),configured]
    ports=[preferred_port] if explicit and preferred_port else list(dict.fromkeys(
        [p for p in ([configured_port,50055,3972] if robot=='reachy' else [443]) if p]))
    own={r.get('address') for r in plan.get('interfaces',[]) if isinstance(r,dict)}
    queues=[]
    for row in plan.get('interfaces',[])[:16]:
        try:
            address=ipv4(row.get('address'));mask=row.get('mask')
            network=ipaddress.IPv4Network(str(address)+'/'+str(mask),strict=False)
            if address is None or network.prefixlen==0:
                continue
        except (AttributeError,ValueError,TypeError):continue
        values=list(hints)
        if not explicit:
            if named_peers:
                values.extend(ipv4(v) for v in named_peers.get(str(address), []))
            values.extend(ipv4(v) for v in row.get('neighbours',[])[:64])
            # No /16 sweep (including link-local), Internet scan or gateway hop.
            if 24<=network.prefixlen<=30:
                values.extend(network.hosts())
        queue=[]
        for value in dict.fromkeys(values):
            if value is None or value not in network or str(value) in own or value in (network.network_address,network.broadcast_address):continue
            queue.extend((str(value),p,str(address)) for p in ports)
        queues.append(queue)
    result=[];seen=set()
    # Round-robin gives each wired link's hints a chance before a subnet sweep.
    for i in range(max(map(len,queues),default=0)):
        for queue in queues:
            if i<len(queue) and queue[i] not in seen:
                seen.add(queue[i]);result.append(queue[i])
                if len(result)==512:return result
    return result


def select(robot,saved,plan,probe,stop=None,notify=None,route=route_source,tcp=None,budget=6.,resolve=None):
    stop=stop or threading.Event();notify=notify or (lambda result,endpoint='':None)
    if stop.is_set():raise NetworkSelectionError('Ethernet discovery cancelled. No connection or control follows STOP.')
    if not isinstance(plan,dict) or plan.get('ethernet_first') is not True:
        notify('SavedEndpoint');return Selection(saved)
    if not isinstance(plan.get('interfaces'),list):
        raise NetworkSelectionError('Invalid Ethernet interface inventory; reconnect explicitly.')
    if not plan['interfaces']:
        notify('NoEthernet');return Selection(saved)
    notify('CheckingEthernet')
    deadline=time.monotonic()+budget
    named_peers = resolve(plan['interfaces'], stop, min(.5, budget)) if resolve and not plan.get('ethernet_host') else None
    items=candidates(robot,saved,plan,named_peers)
    if stop.is_set():
        raise NetworkSelectionError('Ethernet discovery cancelled. No connection or control follows STOP.')
    if tcp is None:
        def tcp(host, port, source):
            timeout = .2
            if robot == 'reachy' and host == REACHY_DIRECT_ADDRESS:
                timeout = REACHY_DIRECT_TCP_SECONDS
            return tcp_open(host, port, source, min(timeout, max(0, deadline - time.monotonic())))
    pool=ThreadPoolExecutor(max_workers=32,thread_name_prefix='RobotHub-wired-readonly')
    def check(item):
        host,port,source=item
        if stop.is_set() or time.monotonic()>=deadline:return None
        try:
            if route(host,port)!=source or not tcp(host,port,source) or stop.is_set() or time.monotonic()>=deadline:return None
            # The callback has its own bounded public RPC; no credentials/control.
            if probe(host,port) and not stop.is_set() and route(host,port)==source:
                return item
        except Exception:
            return None  # Never reflect arbitrary network/SDK details.
        return None
    futures=[pool.submit(check,item) for item in items]
    try:
        pending=set(futures)
        while pending and not stop.is_set() and time.monotonic()<deadline:
            _,pending=wait(pending,timeout=min(.05,max(0,deadline-time.monotonic())))
        if stop.is_set():raise NetworkSelectionError('Ethernet discovery cancelled. No connection or control follows STOP.')
        if pending:
            # Incomplete discovery must not hide a second robot and select one by
            # race. A new explicit attempt can use a concrete endpoint override.
            notify('EthernetTimeout');raise NetworkSelectionError('Ethernet search did not finish within its deadline; set an endpoint override or retry.')
        found=[f.result() for f in futures if f.done() and not f.cancelled() and f.result()]
        hosts={item[0] for item in found}
        if len(hosts)>1:
            notify('AmbiguousEthernet');raise NetworkSelectionError('Multiple matching robots on Ethernet; choose the intended Ethernet endpoint.')
        if found:
            host,port,source=found[0]
            endpoint=host+':'+str(port) if robot=='reachy' else host
            selection=Selection(endpoint,source,port,route);selection.ensure()
            notify('EthernetSelected',endpoint);return selection
        notify('EthernetUnavailable');return Selection(saved)
    finally:
        for f in futures:f.cancel()
        pool.shutdown(wait=False,cancel_futures=True)


class CheckedClient:
    def __init__(self,client,selection):self.client,self.selection=client,selection
    def __getattr__(self,name):
        value=getattr(self.client,name)
        if name not in ('discover','read','command','command_pose') or not callable(value):return value
        def checked(*args,**kwargs):
            self.selection.ensure();return value(*args,**kwargs)
        return checked
