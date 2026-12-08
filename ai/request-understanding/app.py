"""Minimal local HTTP service for request understanding."""

from contextlib import asynccontextmanager
from threading import Lock

from fastapi import FastAPI, HTTPException, Request, status
from fastapi.responses import JSONResponse
from pydantic import BaseModel, ConfigDict, field_validator

from request_understanding_core import (
    generate_response,
    load_model,
    parse_output,
)


PERMITTED_URGENCIES = ["Low", "Medium", "High", "Emergency"]


class CatalogueOption(BaseModel):
    model_config = ConfigDict(extra="forbid")

    optionId: str
    categoryName: str
    serviceName: str

    @field_validator("optionId", "categoryName", "serviceName")
    @classmethod
    def validate_non_empty(cls, value: str) -> str:
        trimmed = value.strip()
        if not trimmed:
            raise ValueError("catalogue option values must be non-empty strings")
        return trimmed


class RequestUnderstandingInput(BaseModel):
    model_config = ConfigDict(extra="forbid")

    request: str
    options: list[CatalogueOption]
    urgencyOptions: list[str]

    @field_validator("request")
    @classmethod
    def validate_request(cls, value: str) -> str:
        trimmed = value.strip()
        if not trimmed:
            raise ValueError("request must be a non-empty string")
        return trimmed

    @field_validator("options")
    @classmethod
    def validate_options(cls, value: list[CatalogueOption]) -> list[CatalogueOption]:
        if not value:
            raise ValueError("options must contain at least one catalogue option")
        option_ids = [option.optionId for option in value]
        if len(option_ids) != len(set(option_ids)):
            raise ValueError("options must have unique optionId values")
        return value

    @field_validator("urgencyOptions")
    @classmethod
    def validate_urgency_options(cls, value: list[str]) -> list[str]:
        if value != PERMITTED_URGENCIES:
            raise ValueError(
                "urgencyOptions must be Low, Medium, High and Emergency"
            )
        return value


class RequestUnderstandingOutput(BaseModel):
    matched: bool
    optionId: str | None
    problem: str
    urgency: str | None


inference_lock = Lock()


@asynccontextmanager
async def lifespan(application: FastAPI):
    application.state.tokenizer = None
    application.state.model = None
    application.state.model_loaded = False
    application.state.model_error = None

    try:
        application.state.tokenizer, application.state.model = load_model()
        application.state.model_loaded = True
    except Exception as error:
        application.state.model_error = str(error)

    yield

    application.state.tokenizer = None
    application.state.model = None


app = FastAPI(
    title="Near Me Help Request Understanding",
    version="1.0.0",
    lifespan=lifespan,
)


@app.exception_handler(ValueError)
async def value_error_handler(
    request: Request,
    error: ValueError,
) -> JSONResponse:
    return JSONResponse(
        status_code=status.HTTP_422_UNPROCESSABLE_CONTENT,
        content={"detail": str(error)},
    )


@app.get("/health")
def health(request: Request) -> dict[str, object]:
    return {
        "status": "running",
        "modelLoaded": request.app.state.model_loaded,
        "modelError": request.app.state.model_error,
    }


@app.post(
    "/api/ai/request-understanding",
    response_model=RequestUnderstandingOutput,
)
def understand_request(
    body: RequestUnderstandingInput,
    request: Request,
) -> RequestUnderstandingOutput:
    if not request.app.state.model_loaded:
        raise HTTPException(
            status_code=status.HTTP_503_SERVICE_UNAVAILABLE,
            detail="The request-understanding model is not loaded.",
        )

    try:
        with inference_lock:
            raw_output = generate_response(
                request.app.state.tokenizer,
                request.app.state.model,
                body.request,
                [option.model_dump() for option in body.options],
                body.urgencyOptions,
            )
        parsed_output = parse_output(
            raw_output,
            [option.model_dump() for option in body.options],
            body.urgencyOptions,
        )
    except ValueError as error:
        raise HTTPException(
            status_code=status.HTTP_502_BAD_GATEWAY,
            detail=f"The model returned invalid output: {error}",
        ) from error
    except Exception as error:
        raise HTTPException(
            status_code=status.HTTP_500_INTERNAL_SERVER_ERROR,
            detail="Request-understanding inference failed.",
        ) from error

    return RequestUnderstandingOutput(**parsed_output)
