"""Passes connections from this computer to the reader. The target is fixed, so it cannot be used to reach anything else."""

import asyncio

TARGET = ("ai", 8072)


async def _copy(source: asyncio.StreamReader, target: asyncio.StreamWriter) -> None:
    try:
        while data := await source.read(65536):
            target.write(data)
            await target.drain()
    except OSError:
        pass
    finally:
        target.close()


async def _connect(source: asyncio.StreamReader, back: asyncio.StreamWriter) -> None:
    try:
        reader, writer = await asyncio.open_connection(*TARGET)
    except OSError:
        back.close()
        return
    await asyncio.gather(_copy(source, writer), _copy(reader, back))


async def main() -> None:
    server = await asyncio.start_server(_connect, "0.0.0.0", 8072)  # noqa: S104 (published only on 127.0.0.1)
    async with server:
        await server.serve_forever()


if __name__ == "__main__":
    asyncio.run(main())
