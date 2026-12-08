# Request Understanding Service

This directory contains a minimal local FastAPI service for
`Qwen/Qwen2.5-1.5B-Instruct`.

The service binds to `127.0.0.1`, loads the model once at startup, and uses
CPU float32 inference. The first start can download the pinned model into the
local Hugging Face cache; later starts reuse that cache.

## Install

From the repository root:

```powershell
cd ai\request-understanding
.\.venv\Scripts\python.exe -m pip install -r requirements.txt
```

## Run validation tests

```powershell
.\.venv\Scripts\python.exe -m unittest -v test_request_understanding.py
```

## Start the local service

```powershell
.\.venv\Scripts\python.exe -m uvicorn app:app --host 127.0.0.1 --port 8001
```

Model loading happens during service startup and can take time. The service is
available only on the local computer.

## Health check

```powershell
Invoke-RestMethod -Uri "http://127.0.0.1:8001/health"
```

## Example Python service request

In the application flow, ASP.NET Core supplies these temporary catalogue
options and maps the selected option back to database GUIDs. Database UUIDs are
not sent to Qwen.

```powershell
$body = @{
    request = "My kitchen tap is leaking badly and needs urgent repair."
    options = @(
        @{
            optionId = "S001"
            categoryName = "Plumbing"
            serviceName = "Kitchen tap repair"
        }
    )
    urgencyOptions = @("Low", "Medium", "High", "Emergency")
} | ConvertTo-Json -Depth 4

Invoke-RestMethod `
    -Method Post `
    -Uri "http://127.0.0.1:8001/api/ai/request-understanding" `
    -ContentType "application/json" `
    -Body $body
```

A matched response uses a supplied `optionId`; a no-match response sets it to
`null`. `urgency` is one of the supplied values or `null`.

## Standalone model verifier

```powershell
.\.venv\Scripts\python.exe .\test_model.py
```
