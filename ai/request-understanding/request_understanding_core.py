"""Shared model, prompt and validation helpers for request understanding."""

import json
from typing import Any

import torch
from transformers import AutoModelForCausalLM, AutoTokenizer


MODEL_NAME = "Qwen/Qwen2.5-1.5B-Instruct"
MODEL_REVISION = "989aa7980e4cf806f80c7fef2b1adb7bc71aa306"
REQUIRED_KEYS = ("matched", "optionId", "problem", "urgency")
MAX_INPUT_TOKENS = 8192
MAX_NEW_TOKENS = 128

SYSTEM_PROMPT = """You extract structured information from local-service requests.
Select only from the allowed category/service options supplied with the request.
Every option has a temporary optionId and category/service names.
If one option is a reasonable match, set matched to true and return its exact optionId.
If no option is suitable, set matched to false and optionId to null.
Do not invent, shorten, translate, or otherwise modify an optionId, category, or service name.
Choose urgency only from the supplied urgencyOptions. Use null if urgency cannot be determined reliably.
Return exactly one valid JSON object.
The object must contain exactly these keys: matched, optionId, problem, urgency.
problem must be a non-empty string.
Do not include Markdown, labels, comments, or any text outside the JSON object."""


def build_messages(
    request: str,
    options: list[dict[str, str]],
    urgency_values: list[str],
) -> list[dict[str, str]]:
    catalogue_context = json.dumps(
        {
            "options": options,
            "urgencyOptions": urgency_values,
        },
        ensure_ascii=False,
        separators=(",", ":"),
    )
    return [
        {"role": "system", "content": SYSTEM_PROMPT},
        {
            "role": "user",
            "content": f"Catalogue:\n{catalogue_context}\n\nCustomer request:\n{request}",
        },
    ]


def validate_output(
    raw_output: str,
    options: list[dict[str, str]],
    urgency_values: list[str],
) -> tuple[bool, str]:
    duplicate_key = None

    def reject_duplicate_keys(pairs: list[tuple[str, object]]) -> dict[str, object]:
        nonlocal duplicate_key
        result: dict[str, object] = {}
        for key, value in pairs:
            if key in result and duplicate_key is None:
                duplicate_key = key
            result[key] = value
        return result

    try:
        parsed_output = json.loads(
            raw_output,
            object_pairs_hook=reject_duplicate_keys,
        )
    except json.JSONDecodeError as error:
        return False, f"JSON parsing failed: {error.msg}"

    if not isinstance(parsed_output, dict):
        return False, "Output is not a JSON object."

    if duplicate_key is not None:
        return False, f'Duplicate JSON key: "{duplicate_key}".'

    if set(parsed_output) != set(REQUIRED_KEYS):
        return False, (
            "JSON object must contain exactly these keys: "
            f"{', '.join(REQUIRED_KEYS)}."
        )

    matched = parsed_output["matched"]
    option_id = parsed_output["optionId"]
    problem = parsed_output["problem"]
    urgency = parsed_output["urgency"]

    if not isinstance(matched, bool):
        return False, 'Value for "matched" must be a boolean.'

    valid_option_ids = {
        option["optionId"]
        for option in options
    }
    if matched:
        if not isinstance(option_id, str) or option_id not in valid_option_ids:
            return False, 'Value for "optionId" must identify a supplied option.'
    elif option_id is not None:
        return False, 'Value for "optionId" must be null when "matched" is false.'

    if not isinstance(problem, str) or not problem.strip():
        return False, 'Value for "problem" must be a non-empty string.'

    if urgency is not None and (
        not isinstance(urgency, str) or urgency not in urgency_values
    ):
        return False, 'Value for "urgency" must be a permitted urgency value or null.'

    return True, "Output is valid catalogue-aware request-understanding JSON."


def parse_output(
    raw_output: str,
    options: list[dict[str, str]],
    urgency_values: list[str],
) -> dict[str, Any]:
    is_valid, validation_message = validate_output(
        raw_output,
        options,
        urgency_values,
    )
    if not is_valid:
        raise ValueError(validation_message)
    return json.loads(raw_output)


def load_model() -> tuple[Any, Any]:
    tokenizer = AutoTokenizer.from_pretrained(
        MODEL_NAME,
        revision=MODEL_REVISION,
        local_files_only=False,
    )
    model = AutoModelForCausalLM.from_pretrained(
        MODEL_NAME,
        revision=MODEL_REVISION,
        torch_dtype=torch.float32,
        local_files_only=False,
    )
    model.to(torch.device("cpu"))
    model.eval()
    return tokenizer, model


def generate_response(
    tokenizer: Any,
    model: Any,
    request: str,
    options: list[dict[str, str]],
    urgency_values: list[str],
) -> str:
    prompt = tokenizer.apply_chat_template(
        build_messages(request, options, urgency_values),
        tokenize=False,
        add_generation_prompt=True,
    )
    model_inputs = tokenizer(
        [prompt],
        return_tensors="pt",
        truncation=False,
    )
    input_length = model_inputs.input_ids.shape[1]
    context_limit = min(
        MAX_INPUT_TOKENS,
        _finite_model_limit(tokenizer, model),
    ) - MAX_NEW_TOKENS
    if input_length > context_limit:
        raise ValueError(
            "Request and service catalogue exceed the safe model input limit. "
            "No catalogue data was truncated."
        )
    model_inputs = model_inputs.to(torch.device("cpu"))

    with torch.inference_mode():
        generated = model.generate(
            **model_inputs,
            max_new_tokens=MAX_NEW_TOKENS,
            do_sample=False,
            num_beams=1,
        )

    response_token_ids = generated[:, input_length:]
    return tokenizer.batch_decode(
        response_token_ids,
        skip_special_tokens=True,
    )[0].strip()


def _finite_model_limit(tokenizer: Any, model: Any) -> int:
    tokenizer_limit = getattr(tokenizer, "model_max_length", 0)
    model_limit = getattr(model.config, "max_position_embeddings", 0)
    limits = [
        int(limit)
        for limit in (tokenizer_limit, model_limit)
        if isinstance(limit, int) and 0 < limit < 1_000_000
    ]
    return min(limits) if limits else MAX_INPUT_TOKENS
