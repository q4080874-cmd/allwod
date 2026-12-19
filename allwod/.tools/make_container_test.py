"""生成一个 1.0.1 容器格式的 .wod，用来验证打包后的 EXE 能打开新格式。"""
import json
import os
import struct
import zipfile
import zlib


def tiny_png() -> bytes:
    raw = (b"\x00" + b"\xff\x00\x00" * 2) * 2

    def chunk(kind: bytes, data: bytes) -> bytes:
        body = kind + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)

    return (b"\x89PNG\r\n\x1a\n"
            + chunk(b"IHDR", struct.pack(">IIBBBBB", 2, 2, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw))
            + chunk(b"IEND", b""))


def main() -> None:
    folder = os.path.join(os.environ["TEMP"], "allwod-container-test")
    os.makedirs(folder, exist_ok=True)
    document = {
        "version": 1,
        "nextId": 3,
        "tree": [
            {"id": "1", "type": "folder", "name": "容器测试", "children": [
                {"id": "2", "type": "media", "name": "红点", "media": "media/abc.png", "children": []}
            ]}
        ],
    }
    path = os.path.join(folder, "容器.wod")
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as archive:
        archive.writestr("document.json", json.dumps(document, ensure_ascii=False, indent=2))
        archive.writestr("media/abc.png", tiny_png())
    print(path, os.path.getsize(path))


if __name__ == "__main__":
    main()
