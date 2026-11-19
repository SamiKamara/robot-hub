"""Relay PCM to or from Reachy's onboard ReSpeaker over the selected SSH route."""
from contextlib import contextmanager
import ipaddress
import json
import os
from pathlib import Path
import re
import socket
import sys
import tempfile
import time

import paramiko


RATE = 24000
FRAME_BYTES = RATE * 2 // 50
MAX_PLAY_BYTES = RATE * 2 * 45
CARD = re.compile(r'^card (\d+): (.*), device (\d+): (.*)$', re.MULTILINE)
RESPEAKER = re.compile(r'respeaker|arrayuac|seeed', re.IGNORECASE)


class AudioUnavailable(Exception):
    pass


class FirstHost(paramiko.MissingHostKeyPolicy):
    """Record first use only after login. Existing host keys still have to match."""

    def __init__(self):
        self.key = None

    def missing_host_key(self, client, hostname, key):
        self.key = (hostname, key.get_name(), key)


@contextmanager
def connect_audio(client, config):
    host, source = config['host'], config['source']
    if not re.fullmatch(r'[A-Za-z0-9.-]{1,253}', host):
        raise ValueError('Invalid Reachy host')
    if source:
        ipaddress.IPv4Address(source)
    known_hosts = Path(config['knownHosts'])
    client.load_system_host_keys()
    if known_hosts.exists():
        client.load_host_keys(str(known_hosts))
    first = FirstHost()
    client.set_missing_host_key_policy(first)
    password = config['password'] or None
    with socket.create_connection((host, 22), timeout=3, source_address=(source, 0) if source else None) as wire:
        client.connect(host, sock=wire, username=config['username'], password=password,
                       allow_agent=password is None, look_for_keys=password is None,
                       timeout=3, auth_timeout=3, banner_timeout=3, channel_timeout=3)
        if first.key:
            client.get_host_keys().add(*first.key)
            known_hosts.parent.mkdir(parents=True, exist_ok=True)
            fd, temp = tempfile.mkstemp(dir=known_hosts.parent, prefix='reachy-audio-')
            os.close(fd)
            try:
                client.save_host_keys(temp)
                os.replace(temp, known_hosts)
            finally:
                Path(temp).unlink(missing_ok=True)
        yield client


def respeaker_device(client, executable):
    _, out, _ = client.exec_command(f'LC_ALL=C {executable} -l', timeout=3)
    with out.channel:
        listing = out.read(8192).decode('utf-8', errors='replace')
        if out.channel.recv_exit_status() != 0:
            raise AudioUnavailable()
    matches = {(card, device) for card, label, device, name in CARD.findall(listing)
               if RESPEAKER.search(label + ' ' + name)}
    if len(matches) != 1:
        raise AudioUnavailable()
    card, device = matches.pop()
    return f'plughw:{card},{device}'


def audio_channel(client, executable):
    device = respeaker_device(client, executable)
    # Only known ALSA commands and numeric device IDs reach the remote shell.
    stdin, out, _ = client.exec_command(
        f'exec {executable} -q -D {device} -t raw -f S16_LE -c 1 -r {RATE} '
        '--buffer-time=120000 --period-time=20000 -', timeout=3)
    return stdin, out.channel


def capture(client, output):
    _, channel = audio_channel(client, 'arecord')
    with channel:
        while block := channel.recv(FRAME_BYTES):
            output.write(block)
            output.flush()
    raise AudioUnavailable()


def play(client, pcm):
    if not pcm or len(pcm) > MAX_PLAY_BYTES or len(pcm) % 2:
        raise ValueError('Invalid playback PCM')
    _, channel = audio_channel(client, 'aplay')
    with channel:
        start = time.monotonic()
        # Limit queued audio so closing the session stops playback promptly.
        for offset in range(0, len(pcm), FRAME_BYTES):
            remaining = start + offset / (RATE * 2) - .08 - time.monotonic()
            if remaining > 0:
                time.sleep(remaining)
            channel.sendall(pcm[offset:offset + FRAME_BYTES])
        channel.shutdown_write()
        deadline = start + len(pcm) / (RATE * 2) + 2
        while not channel.exit_status_ready() and time.monotonic() < deadline:
            time.sleep(.02)
        if not channel.exit_status_ready() or channel.recv_exit_status() != 0:
            raise AudioUnavailable()


def main():
    try:
        config = json.loads(sys.stdin.buffer.readline(65536))
        operation = sys.argv[1]
        pcm = sys.stdin.buffer.read(MAX_PLAY_BYTES + 1) if operation == 'play' else None
        with paramiko.SSHClient() as client:
            with connect_audio(client, config) as connected:
                if operation == 'capture':
                    capture(connected, sys.stdout.buffer)
                elif operation == 'play':
                    play(connected, pcm)
                else:
                    raise ValueError('Invalid Reachy audio operation')
    except paramiko.AuthenticationException:
        return 10
    except paramiko.BadHostKeyException:
        return 11
    except AudioUnavailable:
        return 12
    except (OSError, paramiko.SSHException, ValueError, KeyError):
        return 13
    return 0


if __name__ == '__main__':
    sys.exit(main())
