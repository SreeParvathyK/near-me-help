# Near Me Help Developer Handover

## 1. Project overview

**Project title:** An AI-Based Framework for Local Service Understanding and Provider Recommendation.

Near Me Help is an M.Tech dissertation project for discovering local service
providers, understanding natural-language customer needs, and managing service
requests, bookings, reviews and provider verification.

### Technology stack

- Frontend: Angular 22, TypeScript, CoreUI and RxJS.
- Backend: ASP.NET Core 10 Minimal APIs, ASP.NET Core Identity and JWT.
- Data: EF Core and PostgreSQL (Neon).
- Local AI service: Python, FastAPI, Uvicorn, CPU-only PyTorch and Transformers.
- Testing:
  - Angular/Vitest
  - .NET/xUnit
  - Python `unittest`

### Architecture

The Angular application calls the ASP.NET API, using a development proxy for
`/api`. The API owns authentication, authorization, database workflows and
validation. The request-understanding AI feature is hosted separately in a
local FastAPI process; ASP.NET sends a catalogue-constrained request to Python
and maps the validated temporary option ID back to database IDs.

Primary references:

- `BACKEND_API.md`
- `src/Api/`
- `frontend/near-me-help-ui/`
- `ai/request-understanding/`
- `ai/review-analysis/`

### Main application features

- Public service-category/city provider discovery.
- Customer and Provider registration, shared login, JWT session handling and
  role-based navigation.
- Provider profile, service, service-area and availability management.
- Admin provider verification.
- Customer service-request and booking workflow.
- Provider booking acceptance, rejection and completion.
- Reviews with one review per completed booking.
- Recipient-scoped notifications with read/unread UI.
- Customer-only catalogue-aware natural-language request understanding.

## 2. Current implementation status

### Implemented and evidenced by source/tests

- ASP.NET authentication and role authorization.
- Customer and Provider public registration; Admin account provisioning is
  registered only in Development and remains Admin-role protected.
- Angular JWT interceptor, authenticated workspaces and role guards.
- Public and authenticated service/provider discovery.
- Real service requests and booking creation, provider actions and cancellation
  logic.
- Provider profile, services, service areas and availability.
- Admin provider verification workflow.
- Public review listing and customer review submission.
- `BookingResponse.hasReview` prevents already-reviewed bookings from appearing
  as eligible after navigation or refresh.
- Notifications backend plus authenticated header bell, global unread count,
  per-user and per-workspace filtering, mark-read and mark-all-read.
- Development-only `POST /api/admin/provision`.

### Tested

Recent development checks have included:

- Focused Angular and .NET tests for the implemented workflows.
- Full Angular and .NET test suites after major integration stages.
- Angular production builds.
- Python unit and syntax checks for Request Understanding.

Exact current pass counts and runtime connectivity are **To be verified** by
the incoming developer because the working tree and running service processes
may differ from the inspected state.

### AI Module 1 – Request Understanding: implemented

- Model: `Qwen/Qwen2.5-1.5B-Instruct`.
- Pinned revision:
  `989aa7980e4cf806f80c7fef2b1adb7bc71aa306`.
- Local FastAPI service: `ai/request-understanding/`.
- CPU-only float32 inference; the model is loaded once at service startup.
- ASP.NET supplies temporary catalogue option IDs and supported urgency values.
- Python selects only from supplied options.
- ASP.NET validates the response and maps it to real catalogue GUIDs and names.
- Angular feature appears only on the authenticated Customer dashboard.
- It is preview-only and does not create a service request or booking.
- Preserve this module unless inspection identifies a necessary defect.

### AI Module 2 – Provider Recommendation: planned / partial design only

Implemented evidence:

- Deterministic provider discovery with category/service, location and
  availability eligibility.
- Existing provider/service/service-area data needed by a recommendation layer.

Not implemented in source:

- AI/semantic provider recommendation.
- Hybrid ranking scores.
- NDCG/MRR/Recall evaluation.
- Recommendation endpoint or Angular ranking display.

Do not label the existing deterministic provider search as AI recommendation.

### AI Module 3 – Review Aspect-Based Sentiment Analysis: planned

Database design:

- `ReviewAnalysisRun` and `ReviewAspectSentiment` entities, tables, constraints
  and relationships already exist.
- Supported persisted aspects: Workmanship, Punctuality, Communication and
  PriceTransparency.
- Persisted sentiments: Positive, Negative and Neutral.
- A completed run with an absent aspect row is intended to represent
  `NotMentioned` without a schema change.

Dataset:

- `ai/review-analysis/DATASET_SPECIFICATION.md`
- `ai/review-analysis/examples.jsonl` — 8 illustrative examples.
- `ai/review-analysis/datasets/pilot_reviews.jsonl` — 30 pilot records.
- `ai/review-analysis/datasets/reviews.jsonl` — 400 synthetic records.
- The 400-record file has structural quota, evidence and duplicate checks, but
  its semantic annotations require final human adjudication; do not treat the
  synthetic data as verified ground truth.

Not implemented:

- Final ABSA model selection and local benchmark.
- Baseline and fine-tuning experiments.
- Python review-analysis service.
- ASP.NET analysis service/endpoints/background processing.
- Review-level prediction display and provider-level aspect summaries.
- Provider average-rating/review-count response fields.

## 3. Database and test data protection

The existing Neon PostgreSQL database contains important application records,
including user accounts, provider profiles, services, bookings, reviews and
notifications.

- Preserve all existing records.
- Never reset, recreate, truncate, delete, overwrite or bulk-reseed data without
  my explicit approval.
- Reuse existing Admin, Customer and Provider test accounts where possible.
- Never invent or expose passwords.
- I will provide credentials locally through Git-ignored configuration when
  required.
- Do not put connection strings, tokens, passwords or signing keys in this file,
  committed configuration or source control.
- Create additional test accounts only when necessary through the existing
  registration flow.
- Store any test credentials securely in a Git-ignored local file.
- Do not create or elevate Admin accounts, or change existing passwords or roles,
  without approval.
- Check Neon usage before intensive database operations. If usage exceeds 50% of
  the applicable plan limit, stop and inform me. If usage cannot be checked, ask
  before intensive operations.

## 4. AI and cost constraints

- Use only free, locally runnable models and libraries.
- Do not introduce paid hosted AI APIs, per-request charges or a runtime
  dependency on subscription-based AI services.
- Local model use remains constrained by CPU, RAM, storage and runtime latency;
  it does not mean physically unlimited capacity.
- Verify the actual hardware and software on my personal Windows computer.
  Do not assume it is identical to the previous development environment.
- Inspect the existing Python virtual environment and dependency pins before
  proposing additions.
- Preserve the existing Request Understanding module unless a necessary defect
  is identified and approved.
- Never send customer review data to external hosted inference services.

## 5. Pending work and recommended sequence

1. **Environment verification**
   - Check current Git status, .NET/Python/Node versions, hardware, disk/RAM,
     configured API/Python processes and test commands.
   - Confirm current database connectivity and Neon usage read-only.

2. **ABSA data adjudication**
   - Perform final human review of flagged synthetic annotations and class
     balance.
   - Validate the 400-record file against the specification without changing
     genuine data or splits arbitrarily.
   - Establish an independent genuine held-out review set before performance
     claims.

3. **Model and baseline selection**
   - Retain TF-IDF + Logistic Regression as the deterministic baseline.
   - Benchmark a lightweight aspect classifier/ABSA approach locally.
   - Verify model licence, pinned revision, CPU latency and peak memory.

4. **Evaluation**
   - Report per-aspect precision, recall and F1, four-class macro-F1,
     sentiment-only macro-F1, mention-detection F1, confusion matrices,
     class-support counts and exact four-aspect match.

5. **Provider Recommendation**
   - Implement eligibility filtering first: approved provider, active matching
     service, location/service area and availability.
   - Add a deterministic baseline before semantic ranking.
   - Compare with a lightweight hybrid/embedding ranker and evaluate MRR,
     Recall@K and NDCG@K on labelled relevance data.

6. **Review-analysis integration**
   - Keep it separate from Request Understanding.
   - Add a local Python review-analysis runtime, ASP.NET client/service and
     validated endpoints only after the model and dataset pass evaluation.
   - Derive `NotMentioned` from absent rows in a successfully completed run.

7. **UI integration**
   - Add review-level aspect results and provider summaries without replacing
     ordinary customer ratings.
   - Expose average rating and rated-review count independently of AI analysis.

8. **End-to-end testing**
   - Test review analysis, provider recommendations, existing booking/review
     flows, notifications, authorization, failure handling and repeated runs.
   - Verify no existing records are changed by automated tests.

## 6. Developer instructions

- Inspect the existing implementation before proposing or applying changes.
- Avoid duplicate implementations, broad rewrites and unrelated
  frontend/backend changes.
- Work in small, testable stages and report changed files and test results.
- Ask for approval before destructive, database-affecting or scope-changing
  operations.
- Never include passwords, tokens, connection strings, signing keys or other
  secrets in this document or new committed files.
- Treat the repository's current dirty state as important:
  many implementation files are modified or untracked. Do not overwrite,
  reset, commit or discard them without explicit approval.

## First Steps for Claude Code

1. Read this document.
2. Inspect the repository, Git status, tests, running services and local
   environment in read-only mode.
3. Identify what is actually implemented versus documented or planned.
4. Report discrepancies, blockers and a minimal staged plan.
5. Wait for my approval before making any file, configuration, dependency or
   database change.
