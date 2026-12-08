"""Verify Qwen request-understanding inference using local CPU execution."""

import time

from request_understanding_core import (
    MODEL_NAME,
    MODEL_REVISION,
    generate_response,
    load_model,
    validate_output,
)


SAMPLE_REQUEST = "My kitchen tap is leaking badly and needs urgent repair."
SAMPLE_OPTIONS = [
    {
        "optionId": "S001",
        "categoryName": "Plumbing",
        "serviceName": "Kitchen tap repair",
    },
    {
        "optionId": "S002",
        "categoryName": "Electrical",
        "serviceName": "Electrical repairs",
    },
]
URGENCY_OPTIONS = ["Low", "Medium", "High", "Emergency"]


def main() -> None:
    tokenizer = None
    model = None

    try:
        print(f"Model repository: {MODEL_NAME}")
        print(f"Revision: {MODEL_REVISION}")
        print("Loading tokenizer and model on CPU.")
        tokenizer, model = load_model()
    except Exception as error:
        print("\nModel loading failed.")
        print("Check the internet connection and disk space for the first download.")
        print(f"Details: {error}")
        return

    try:
        started_at = time.perf_counter()
        raw_output = generate_response(
            tokenizer,
            model,
            SAMPLE_REQUEST,
            SAMPLE_OPTIONS,
            URGENCY_OPTIONS,
        )
        elapsed_seconds = time.perf_counter() - started_at

        print(f"\nModel repository: {MODEL_NAME}")
        print(f"Revision: {MODEL_REVISION}")
        print(f"Input: {SAMPLE_REQUEST}")
        print(f"Raw model output: {raw_output}")
        print(f"Elapsed inference time: {elapsed_seconds:.2f} seconds")

        is_valid_output, validation_message = validate_output(
            raw_output,
            SAMPLE_OPTIONS,
            URGENCY_OPTIONS,
        )
        print(f"Valid JSON: {is_valid_output}")
        print(f"Validation: {validation_message}")
    except Exception as error:
        print("\nInference failed.")
        print(f"Details: {error}")


if __name__ == "__main__":
    main()
