# Request Understanding Experiments

## Scope

These were preliminary local-inference experiments for structured extraction. They were not a complete accuracy, robustness, latency, or benchmark evaluation.

## FLAN-T5 Small

- Repository: `google/flan-t5-small`
- Revision: `0fc9ddf78a1e988dac52e2dac162b0ede4fd74ab`
- Licence: Apache 2.0
- Hardware mode: CPU-only
- Sample input: `My kitchen tap is leaking badly and needs urgent repair.`
- Observed outputs:
  - `__name__ = '__main__'`
  - `"category":"Fast Fix","service":"Case repair","problem":"Case repair","problem":"Case repair","problem":"Case repair","problem":"Case repair","problem":"Case repair","problem":"Case repair","problem":"Case repair","problem":"Case repair","problem":"Case repair","problem"`
- Observed inference times:
  - 0.46 seconds for the first recorded structured-JSON attempt.
  - 0.41 seconds for the repeated concise few-shot attempt.
  - 3.28 seconds for a later full test run.
  - 3.86 seconds for an earlier prompt continuation variation.

Result: the model downloaded and ran successfully, but did not produce the required valid four-field JSON consistently.

Observed limitations:

- Unreliable instruction adherence.
- Malformed JSON and extra or repeated fields.
- Missing required fields.
- Output sometimes unrelated to the request.
- Output varied across prompt changes despite deterministic generation.

Cache cleanup: the local FLAN-T5 Small cache was removed after these experiments. Its previous size was approximately 0.29 GB.

## FLAN-T5 Base

- Repository: `google/flan-t5-base`
- Revision: `7bcac572ce56db69c1ea7c8af255c5d7c9672fc2`
- Licence: Apache 2.0
- Hardware mode: CPU-only
- Sample input: `My kitchen tap is leaking badly and needs urgent repair.`
- Status: the model was downloaded and executed in the preliminary experiment, but its exact raw output and inference time were not retained in the available conversation record.

Result: it did not produce the required valid four-field JSON consistently.

Observed limitations:

- Unreliable instruction adherence for the requested strict JSON schema.
- Malformed or incomplete structured outputs.
- Inconsistent output across prompt attempts.

Cache cleanup: the local FLAN-T5 Base cache was removed after these experiments. Its previous size was approximately 0.93 GB.

## Qwen2.5-1.5B-Instruct

- Repository: `Qwen/Qwen2.5-1.5B-Instruct`
- Revision: `989aa7980e4cf806f80c7fef2b1adb7bc71aa306`
- Licence: Apache 2.0
- Parameters: 1.54 billion
- Execution: Local CPU inference using float32
- Hosted inference API: Not used
- Sample input: `My kitchen tap is leaking badly and needs urgent repair.`
- Raw output:

```json
{
  "category": "Home Maintenance",
  "service": "Kitchen Faucet Repair",
  "problem": "Leaking",
  "urgency": "Urgent"
}
```

- Inference time: 11.93 seconds
- JSON validation: Passed
- Validation details: all four required fields were present and each value was a non-empty string.
- Model download: Successful
- Downloaded `model.safetensors` size: 3.09 GB

This was one preliminary successful inference test. It is not a complete accuracy, robustness, latency, or benchmark evaluation. The Qwen model cache and Python virtual environment were preserved.

## Validation requirement

A successful output must be one JSON object containing exactly:

- `category`
- `service`
- `problem`
- `urgency`

Every value must be a non-empty string. Missing keys, extra keys, duplicate JSON members, Markdown wrappers, partial JSON, and explanatory text are treated as invalid. No prediction repair or fabrication is performed by the verifier.

## Conclusion

FLAN-T5 Small and Base remain useful preliminary CPU baselines, but these experiments did not demonstrate sufficient structured-output reliability for direct application integration. The Qwen2.5-1.5B-Instruct test demonstrated better JSON adherence for this single sample and is the current instruction-tuned baseline, pending broader accuracy and edge-case evaluation.
