# Thin wrappers over uv / docker compose / npm. Run `make help`.
COMPOSE := docker compose -f infra/docker-compose.yml --env-file .env

.PHONY: eval eval-dry eval-all-dry profiles help setup setup-gpu dev test lint fmt db-up db-down migrate llm-up pull-models schemas unity-types

help:            ## list targets
	@grep -E '^[a-z-]+:.*##' $(MAKEFILE_LIST) | awk -F':.*## ' '{printf "  %-14s %s\n", $$1, $$2}'
setup:           ## install everything (CPU torch) + node tooling + .env
	uv sync --all-packages --extra speech --extra cpu
	npm install
	test -f .env || cp .env.example .env
setup-gpu:       ## same, CUDA 12.8 torch (team RTX PC)
	uv sync --all-packages --extra speech --extra gpu
dev:             ## run backend with reload on :8000
	cd backend && uv run fastapi dev src/horizonvr_backend/app.py --host 0.0.0.0 --port 8000
test:            ## run all tests
	uv run pytest
lint:            ## ruff lint + format check
	uv run ruff check . && uv run ruff format --check .
fmt:             ## auto-fix lint + format
	uv run ruff check --fix . && uv run ruff format .
db-up:           ## start Postgres
	$(COMPOSE) up -d postgres
db-down:         ## stop infra
	$(COMPOSE) down
migrate:         ## apply Alembic migrations to HVR_DATABASE_URL
	cd backend && uv run alembic upgrade head
llm-up:          ## start Ollama container
	$(COMPOSE) --profile llm up -d ollama
pull-models:     ## pull local benchmark models into Ollama (large downloads; tags unverified)
	$(COMPOSE) exec ollama ollama pull qwen3.5:9b
	$(COMPOSE) exec ollama ollama pull gemma4:12b
schemas:         ## export JSON Schemas from Pydantic contracts
	uv run horizonvr-export-schemas shared/contracts/schemas
eval:            ## benchmark every ENABLED profile (live model calls; default: openrouter)
	uv run horizonvr-eval run
eval-dry:        ## show the benchmark matrix, make no model calls
	uv run horizonvr-eval run --dry-run
eval-all-dry:    ## dry run including disabled profiles (local, Gemini, Claude...)
	uv run horizonvr-eval run --dry-run --all
profiles:        ## list profiles, enabled flags, key presence
	uv run horizonvr-eval profiles
unity-types: schemas ## regenerate C# contracts for the Unity package
	npx quicktype --src-lang schema --lang csharp --framework NewtonSoft \
	  --namespace HorizonVR.Backend.Contracts --array-type list --features complete \
	  -o clients/unity/com.horizonvr.backend-client/Runtime/Generated/Contracts.cs \
	  shared/contracts/schemas/assistant_request.schema.json shared/contracts/schemas/assistant_reply.schema.json
