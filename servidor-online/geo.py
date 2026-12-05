"""
Mapa ao vivo do painel: de onde estão as pessoas com o launcher aberto agora, por cidade e por país.

A localização sai do IP que o /ping já traz (online.py guarda o IP só na memória, para limitar códigos por IP), numa
base que fica aqui no servidor: a DB-IP "IP to City Lite" (https://db-ip.com, licença CC BY 4.0, atualizada todo mês).
Nenhum IP vai para outro serviço, nada disso é gravado em disco, e o painel só recebe contas juntas:
  - países: quantos online e jogando em cada um;
  - cidades: só as com MIN_CITY PCs ou mais (uma cidade com 1 ou 2 PCs não aparece: não dá para apontar ninguém).

A base (~125 MB, formato MMDB da MaxMind) é baixada pelo próprio servidor em DATA_DIR/geo na primeira vez e trocada
quando sai a do mês novo. Até ela chegar, o mapa diz que está carregando. Leitor do formato MMDB aqui mesmo (só a
biblioteca padrão, como o resto do servidor): https://maxmind.github.io/MaxMind-DB/
"""
import gzip
import ipaddress
import mmap
import os
import shutil
import struct
import threading
import time
import urllib.request

import relatorios

DIR = os.path.join(relatorios.DATA_DIR, "geo")
DB_FILE = os.path.join(DIR, "dbip-city-lite.mmdb")
MONTH_FILE = os.path.join(DIR, "mes.txt")   # o mês da base que está aqui (2026-12)
URL = "https://download.db-ip.com/free/dbip-city-lite-{}.mmdb.gz"
MIN_CITY = 3                                 # PCs numa cidade para ela aparecer no mapa
CHECK_EVERY = 6 * 3600                       # confere se já tem a base do mês novo
CACHE_MAX = 50_000                           # IPs já procurados (só na memória; esvazia a cada hora)

_reader = [None]
_status = {"pronto": False, "mes": None, "erro": None}
_cache = {}
_cache_hour = [0]
_lock = threading.Lock()


class Reader:
    """Leitor de um arquivo MMDB (árvore binária de bits do IP + seção de dados), por mmap."""

    META = b"\xab\xcd\xefMaxMind.com"

    def __init__(self, path):
        self._f = open(path, "rb")
        self.buf = mmap.mmap(self._f.fileno(), 0, access=mmap.ACCESS_READ)
        at = self.buf.rfind(self.META)
        if at < 0:
            raise ValueError("não é um arquivo MMDB")
        self.meta, _ = self._decode(at + len(self.META), at + len(self.META))
        self.nodes = self.meta["node_count"]
        self.rec = self.meta["record_size"]
        if self.rec not in (24, 28, 32):
            raise ValueError(f"record_size {self.rec} não suportado")
        self.node_bytes = self.rec // 4
        self.tree_size = self.node_bytes * self.nodes
        self.data_start = self.tree_size + 16
        self.v6 = self.meta.get("ip_version") == 6
        # o começo dos IPv4 numa árvore IPv6 (::/96): 96 bits zero a partir da raiz
        self.v4_start = 0
        if self.v6:
            node = 0
            for _ in range(96):
                if node >= self.nodes:
                    break
                node = self._record(node, 0)
            self.v4_start = node

    def close(self):
        try:
            self.buf.close()
        finally:
            self._f.close()

    def _record(self, node, bit):
        b = self.buf
        o = node * self.node_bytes
        if self.rec == 24:
            o += bit * 3
            return (b[o] << 16) | (b[o + 1] << 8) | b[o + 2]
        if self.rec == 28:
            mid = b[o + 3]
            if bit == 0:
                return ((mid & 0xF0) << 20) | (b[o] << 16) | (b[o + 1] << 8) | b[o + 2]
            return ((mid & 0x0F) << 24) | (b[o + 4] << 16) | (b[o + 5] << 8) | b[o + 6]
        o += bit * 4
        return struct.unpack_from(">I", b, o)[0]

    def lookup(self, ip):
        """O registro do IP (um dict), ou None."""
        addr = ipaddress.ip_address(ip)
        if addr.version == 4:
            bits, n = int(addr), 32
            node = self.v4_start
        else:
            if not self.v6:
                return None
            bits, n = int(addr), 128
            node = 0
        for i in range(n - 1, -1, -1):
            if node >= self.nodes:
                break
            node = self._record(node, (bits >> i) & 1)
        if node <= self.nodes:
            return None  # nada para esse IP (node == nodes) ou a árvore acabou antes
        off = self.data_start + (node - self.nodes - 16)
        return self._decode(off, self.data_start)[0]

    def _size(self, ctrl, off):
        size = ctrl & 0x1F
        b = self.buf
        if size < 29:
            return size, off
        if size == 29:
            return 29 + b[off], off + 1
        if size == 30:
            return 285 + ((b[off] << 8) | b[off + 1]), off + 2
        return 65821 + ((b[off] << 16) | (b[off + 1] << 8) | b[off + 2]), off + 3

    def _decode(self, off, base):
        """(valor, próximo offset). base = o começo da seção de dados (os ponteiros contam dali)."""
        b = self.buf
        ctrl = b[off]
        off += 1
        kind = ctrl >> 5
        if kind == 1:  # ponteiro
            ss = (ctrl >> 3) & 3
            v = ctrl & 7
            if ss == 0:
                p = (v << 8) | b[off]; off += 1
            elif ss == 1:
                p = ((v << 16) | (b[off] << 8) | b[off + 1]) + 2048; off += 2
            elif ss == 2:
                p = ((v << 24) | (b[off] << 16) | (b[off + 1] << 8) | b[off + 2]) + 526336; off += 3
            else:
                p = struct.unpack_from(">I", b, off)[0]; off += 4
            return self._decode(base + p, base)[0], off
        if kind == 0:  # tipo estendido
            kind = 7 + b[off]
            off += 1
        size, off = self._size(ctrl, off)
        if kind == 2:  # texto
            return b[off:off + size].decode("utf-8", "replace"), off + size
        if kind == 3:  # double
            return struct.unpack_from(">d", b, off)[0], off + 8
        if kind == 4:  # bytes
            return bytes(b[off:off + size]), off + size
        if kind in (5, 6, 9, 10):  # inteiros sem sinal
            return int.from_bytes(b[off:off + size], "big"), off + size
        if kind == 8:  # int32
            v = int.from_bytes(b[off:off + size], "big")
            if size == 4 and v >= 1 << 31:
                v -= 1 << 32
            return v, off + size
        if kind == 7:  # mapa
            out = {}
            for _ in range(size):
                k, off = self._decode(off, base)
                v, off = self._decode(off, base)
                out[k] = v
            return out, off
        if kind == 11:  # lista
            out = []
            for _ in range(size):
                v, off = self._decode(off, base)
                out.append(v)
            return out, off
        if kind == 14:  # booleano
            return bool(size), off
        if kind == 15:  # float
            return struct.unpack_from(">f", b, off)[0], off + 4
        raise ValueError(f"tipo {kind} desconhecido no MMDB")


def _name(names):
    if not isinstance(names, dict):
        return ""
    return names.get("pt-BR") or names.get("en") or next(iter(names.values()), "")


def place(ip):
    """(país ISO, nome do país, cidade, estado, lat, lon) do IP, ou None. Com cache na memória."""
    r = _reader[0]
    if r is None or not ip:
        return None
    hour = int(time.time() // 3600)
    with _lock:
        if _cache_hour[0] != hour or len(_cache) > CACHE_MAX:
            _cache.clear()
            _cache_hour[0] = hour
        if ip in _cache:
            return _cache[ip]
    try:
        rec = r.lookup(ip)
    except (ValueError, IndexError, struct.error):
        rec = None
    out = None
    if rec:
        country = rec.get("country") or {}
        loc = rec.get("location") or {}
        subs = rec.get("subdivisions") or []
        cc = country.get("iso_code") or ""
        if cc:
            out = (cc, _name(country.get("names")), _name((rec.get("city") or {}).get("names")),
                   _name(subs[0].get("names")) if subs and isinstance(subs[0], dict) else "",
                   loc.get("latitude"), loc.get("longitude"))
    with _lock:
        _cache[ip] = out
    return out


def snapshot(people):
    """
    O mapa a partir de [(ip, port, jogando), ...] de quem está online agora: as contas por país e por cidade
    (cidades com MIN_CITY PCs ou mais). Nenhum IP sai daqui.
    """
    countries, cities = {}, {}
    unknown = 0
    for ip, port, playing in people:
        p = place(ip)
        if p is None:
            unknown += 1
            continue
        cc, cname, city, region, lat, lon = p
        c = countries.setdefault(cc, {"cc": cc, "nome": cname, "online": 0, "jogando": 0, "ports": {}})
        c["online"] += 1
        c["jogando"] += 1 if playing else 0
        c["ports"][port] = c["ports"].get(port, 0) + 1
        if city and lat is not None and lon is not None:
            k = (cc, city, region)
            t = cities.setdefault(k, {"cc": cc, "cidade": city, "estado": region, "lat": round(lat, 2), "lon": round(lon, 2),
                                       "online": 0, "jogando": 0})
            t["online"] += 1
            t["jogando"] += 1 if playing else 0
    shown = sorted((t for t in cities.values() if t["online"] >= MIN_CITY), key=lambda t: -t["online"])
    return {
        "pronto": _reader[0] is not None, "mes": _status["mes"], "erro": None if _reader[0] else _status["erro"],
        "paises": sorted(countries.values(), key=lambda c: -c["online"]),
        "cidades": shown,
        "cidades_escondidas": sum(1 for t in cities.values() if t["online"] < MIN_CITY),
        "sem_local": unknown, "min_cidade": MIN_CITY,
        "fonte": "IP Geolocation by DB-IP (db-ip.com), CC BY 4.0",
    }


# ------------------------------------------------------------------ a base: baixar e trocar todo mês

def _months():
    """Este mês e o anterior (a do mês novo sai nos primeiros dias)."""
    t = time.gmtime()
    y, m = t.tm_year, t.tm_mon
    py, pm = (y, m - 1) if m > 1 else (y - 1, 12)
    return [f"{y}-{m:02d}", f"{py}-{pm:02d}"]


def _open(month):
    r = Reader(DB_FILE)
    old = _reader[0]
    _reader[0] = r
    _status.update(pronto=True, mes=month, erro=None)
    with _lock:
        _cache.clear()
    if old is not None:
        # quem estiver lendo a velha agora termina antes de fechar
        threading.Timer(60, old.close).start()


def _download(month):
    os.makedirs(DIR, exist_ok=True)
    tmp = DB_FILE + ".part"
    req = urllib.request.Request(URL.format(month), headers={"User-Agent": "LauncherDoRafaOnline"})
    with urllib.request.urlopen(req, timeout=120) as r, gzip.GzipFile(fileobj=r) as gz, open(tmp, "wb") as out:
        shutil.copyfileobj(gz, out, 1 << 20)
    Reader(tmp).close()  # confere que abre antes de trocar
    os.replace(tmp, DB_FILE)
    with open(MONTH_FILE, "w") as f:
        f.write(month)


def loop():
    """Abre a base que já está em DATA_DIR/geo e, a cada 6 horas, baixa a do mês novo quando ela sair."""
    try:
        if os.path.exists(DB_FILE):
            month = open(MONTH_FILE).read().strip() if os.path.exists(MONTH_FILE) else None
            _open(month)
    except Exception as e:
        _status["erro"] = f"a base guardada não abriu ({e})"
    while True:
        want = _months()
        if _status["mes"] != want[0]:
            for month in want:
                if _status["mes"] == month:
                    break  # a do mês novo ainda não saiu, e a do anterior já está aqui
                try:
                    _download(month)
                    _open(month)
                    print(f"geo: base DB-IP de {month} pronta", flush=True)
                    break
                except Exception as e:
                    _status["erro"] = f"não deu para baixar a base de {month} ({e})"
        time.sleep(CHECK_EVERY)
