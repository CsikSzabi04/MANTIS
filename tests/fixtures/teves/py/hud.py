from fastapi import FastAPI, Request, Response

app = FastAPI()


def require(request: Request) -> Response | None:
    if request.headers.get("x-kulcs") != app.state.kulcs:
        return Response(status_code=403)
    return None


@app.post("/mond")
async def mond(request: Request):
    if (deny := require(request)) is not None:
        return deny
    return {"ok": True}


@app.post("/barki")
async def barki(request: Request):
    return {"ok": True}
