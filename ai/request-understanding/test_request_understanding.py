"""Unit tests for request and model-output validation without loading Qwen."""

import unittest
from types import SimpleNamespace
from unittest.mock import MagicMock, patch

from pydantic import ValidationError

import app as service_app
from app import RequestUnderstandingInput
from request_understanding_core import parse_output, validate_output


OPTIONS = [
    {
        "optionId": "S001",
        "categoryName": "Electrical",
        "serviceName": "Electrical Repairs",
    },
    {
        "optionId": "S002",
        "categoryName": "Electrical",
        "serviceName": "Fan Installation",
    },
]
URGENCIES = ["Low", "Medium", "High", "Emergency"]


class RequestValidationTests(unittest.TestCase):
    def request_body(self, **overrides: object) -> dict[str, object]:
        body: dict[str, object] = {
            "request": "  damaged wiring  ",
            "options": OPTIONS,
            "urgencyOptions": URGENCIES,
        }
        body.update(overrides)
        return body

    def test_accepts_non_empty_request_and_trims_it(self) -> None:
        body = RequestUnderstandingInput.model_validate(self.request_body())
        self.assertEqual(body.request, "damaged wiring")

    def test_rejects_empty_request(self) -> None:
        with self.assertRaises(ValidationError):
            RequestUnderstandingInput.model_validate(
                self.request_body(request="   ")
            )

    def test_rejects_missing_request(self) -> None:
        body = self.request_body()
        del body["request"]
        with self.assertRaises(ValidationError):
            RequestUnderstandingInput.model_validate(body)

    def test_rejects_duplicate_option_ids(self) -> None:
        with self.assertRaises(ValidationError):
            RequestUnderstandingInput.model_validate(
                self.request_body(options=[OPTIONS[0], OPTIONS[0]])
            )


class OutputValidationTests(unittest.TestCase):
    def test_accepts_valid_catalogue_option(self) -> None:
        raw = (
            '{"matched":true,"optionId":"S001",'
            '"problem":"Damaged electrical wiring","urgency":"High"}'
        )
        parsed = parse_output(raw, OPTIONS, URGENCIES)
        self.assertEqual(parsed["optionId"], "S001")

    def test_accepts_valid_no_match(self) -> None:
        raw = (
            '{"matched":false,"optionId":null,'
            '"problem":"Ceiling fan installation is required","urgency":"Medium"}'
        )
        self.assertTrue(validate_output(raw, OPTIONS, URGENCIES)[0])

    def test_rejects_unknown_option_id(self) -> None:
        raw = (
            '{"matched":true,"optionId":"S999",'
            '"problem":"Damaged electrical wiring","urgency":"High"}'
        )
        valid, message = validate_output(raw, OPTIONS, URGENCIES)
        self.assertFalse(valid)
        self.assertIn("supplied option", message)

    def test_rejects_option_id_for_no_match(self) -> None:
        raw = (
            '{"matched":false,"optionId":"S001",'
            '"problem":"Damaged electrical wiring","urgency":"High"}'
        )
        self.assertFalse(validate_output(raw, OPTIONS, URGENCIES)[0])

    def test_rejects_invalid_urgency(self) -> None:
        raw = (
            '{"matched":true,"optionId":"S001",'
            '"problem":"Damaged electrical wiring","urgency":"Urgent"}'
        )
        self.assertFalse(validate_output(raw, OPTIONS, URGENCIES)[0])

    def test_accepts_null_urgency(self) -> None:
        raw = (
            '{"matched":true,"optionId":"S001",'
            '"problem":"Damaged electrical wiring","urgency":null}'
        )
        self.assertTrue(validate_output(raw, OPTIONS, URGENCIES)[0])

    def test_rejects_duplicate_keys(self) -> None:
        raw = (
            '{"matched":true,"optionId":"S001",'
            '"problem":"Leak","problem":"Burst","urgency":"High"}'
        )
        valid, message = validate_output(raw, OPTIONS, URGENCIES)
        self.assertFalse(valid)
        self.assertIn("Duplicate JSON key", message)

    def test_rejects_malformed_json(self) -> None:
        valid, message = validate_output("{not-json", OPTIONS, URGENCIES)
        self.assertFalse(valid)
        self.assertIn("JSON parsing failed", message)


class ModelLifecycleTests(unittest.IsolatedAsyncioTestCase):
    async def test_model_is_loaded_once_during_lifespan_startup(self) -> None:
        tokenizer = object()
        model = object()
        application = SimpleNamespace(state=SimpleNamespace())

        with patch.object(
            service_app,
            "load_model",
            return_value=(tokenizer, model),
        ) as load_model:
            async with service_app.lifespan(application):
                self.assertTrue(application.state.model_loaded)
                self.assertIs(application.state.model, model)

        load_model.assert_called_once_with()

    def test_inference_uses_the_existing_lock(self) -> None:
        lock = MagicMock()
        request = SimpleNamespace(
            app=SimpleNamespace(
                state=SimpleNamespace(
                    model_loaded=True,
                    tokenizer=object(),
                    model=object(),
                )
            )
        )
        body = RequestUnderstandingInput.model_validate({
            "request": "Damaged electrical wiring",
            "options": OPTIONS,
            "urgencyOptions": URGENCIES,
        })
        model_output = (
            '{"matched":true,"optionId":"S001",'
            '"problem":"Damaged electrical wiring","urgency":"High"}'
        )

        with (
            patch.object(service_app, "inference_lock", lock),
            patch.object(
                service_app,
                "generate_response",
                return_value=model_output,
            ) as generate_response,
        ):
            result = service_app.understand_request(body, request)

        lock.__enter__.assert_called_once_with()
        lock.__exit__.assert_called_once()
        generate_response.assert_called_once()
        self.assertEqual(result.optionId, "S001")


if __name__ == "__main__":
    unittest.main()
