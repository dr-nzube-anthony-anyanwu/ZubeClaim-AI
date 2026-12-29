"""The service's addresses. It keeps nothing, logs no content, and has no way to change a claim."""

import asyncio
import hmac
import json
import os
import sys
from contextlib import asynccontextmanager
from pathlib import Path
from typing import Annotated

from fastapi import Depends, FastAPI, Header, HTTPException, Request
from pydantic import BaseModel, ConfigDict, Field

from .fields import READER_VERSION
from .reader import refusal
from .scoring import Model

LARGEST_BYTES = 10 * 2**20
SECONDS = int(os.environ.get("ZUBECLAIM_AI_SECONDS", "120"))
LARGEST_ANSWER = 512 * 1024


def _key() -> bytes:
    key = Path(os.environ.get("ZUBECLAIM_AI_KEY_FILE", "/run/secrets/ai_service_key")).read_bytes().strip()
    if len(key) < 32:
        raise RuntimeError("The service key is missing or too short.")
    return key


@asynccontextmanager
async def start(service: FastAPI):
    service.state.key = _key()
    service.state.model = Model()
    service.state.places = asyncio.Semaphore(2)
    yield


app = FastAPI(lifespan=start, docs_url=None, redoc_url=None, openapi_url=None)


def known_caller(request: Request, x_zubeclaim_key: Annotated[str, Header()] = "") -> None:
    if not hmac.compare_digest(x_zubeclaim_key.encode(), request.app.state.key):
        raise HTTPException(401)


@app.get("/health")
def health() -> dict:
    return {"status": "ready", "readerVersion": READER_VERSION}


@app.post("/v1/read", dependencies=[Depends(known_caller)])
async def read_document(request: Request) -> dict:
    content = bytearray()
    async for part in request.stream():
        content += part
        if len(content) > LARGEST_BYTES:
            raise HTTPException(413)
    if not content.startswith((b"%PDF-", b"\x89PNG\r\n\x1a\n", b"\xff\xd8\xff")):
        raise HTTPException(415)
    async with request.app.state.places:
        return await _in_own_process(bytes(content))


async def _in_own_process(content: bytes) -> dict:
    process = await asyncio.create_subprocess_exec(
        sys.executable, "-m", "zubeclaim_ai.reader", stdin=asyncio.subprocess.PIPE, stdout=asyncio.subprocess.PIPE,
        stderr=asyncio.subprocess.DEVNULL, start_new_session=True,
        env={"PATH": "/usr/bin:/bin", "OMP_THREAD_LIMIT": "1", "TMPDIR": "/tmp", "PYTHONDONTWRITEBYTECODE": "1"})  # noqa: S108
    try:
        output, _ = await asyncio.wait_for(process.communicate(content), SECONDS)
    except TimeoutError:
        return refusal("TookTooLong")
    finally:
        _end(process)
    if process.returncode != 0 or len(output) > LARGEST_ANSWER:
        return refusal("Unreadable")
    try:
        return json.loads(output)
    except ValueError:
        return refusal("Unreadable")


def _end(process: asyncio.subprocess.Process) -> None:
    try:
        os.killpg(process.pid, 9)  # also ends the OCR program it may have started
    except ProcessLookupError:
        pass


class Features(BaseModel):
    model_config = ConfigDict(extra="forbid", strict=True)
    schemaVersion: int = Field(ge=1, le=1)
    priceRatio: float = Field(ge=0, le=1000)
    shareOfApprovalLimit: float = Field(ge=0, le=1000)
    sameServiceLast30Days: int = Field(ge=0, le=1000)
    memberClaimsLast30Days: int = Field(ge=0, le=1000)
    clinicMemberClaimsLast7Days: int = Field(ge=0, le=1000)
    daysSinceSameService: int = Field(ge=0, le=90)
    sameDaySameService: int = Field(ge=0, le=1000)
    lines: int = Field(ge=1, le=50)
    largestQuantity: int = Field(ge=1, le=1000)


@app.post("/v1/score", dependencies=[Depends(known_caller)])
def score(features: Features, request: Request) -> dict:
    return request.app.state.model.score(features.model_dump(exclude={"schemaVersion"}))
