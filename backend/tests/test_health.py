def test_health(client):
    r = client.get("/health")
    assert r.status_code == 200
    body = r.json()
    assert body["status"] == "ok" and body["database"] == "ok"
    assert body["llm_profile"] == "alpha" and body["llm_profiles"] == ["alpha", "beta"]


def test_endpoint_end_to_end_with_fake_provider(client, sample_request):
    import json

    from tests import fakes

    fakes.script(
        "a-main",
        json.dumps({"kind": "action", "actions": [{"action": "highlight", "target_id": "KB01_Bowl"}]}),
    )
    r = client.post("/v1/assistant/propose", json=sample_request)
    assert r.status_code == 200 and r.json()["kind"] == "action" and r.json()["model"] == "a-main"
    ev = client.post("/v1/telemetry/events", json={"type": "action_accepted", "request_id": r.json()["request_id"]})
    assert ev.status_code == 201
    assert client.get("/v1/telemetry/events").json()[0]["type"] == "action_accepted"
