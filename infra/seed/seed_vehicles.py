#!/usr/bin/env python3
"""Loads vehicle makes and models (vehicle-makes-models.json) through the admin API. Safe to run again.

Existing makes and models are matched by English name (case-insensitive) and reused; only their sort order is
updated to the list's order. Nothing is deleted or renamed.

Usage:
  NAJM_API=http://localhost:5191 NAJM_TOKEN=<admin access token> python3 infra/seed/seed_vehicles.py
"""
import json
import os
import sys
import urllib.error
import urllib.request
from pathlib import Path

API = os.environ.get("NAJM_API", "http://localhost:5191").rstrip("/") + "/api/v1"
TOKEN = os.environ.get("NAJM_TOKEN") or sys.exit("Set NAJM_TOKEN to an admin access token.")


def call(method, path, body=None):
    request = urllib.request.Request(
        API + path,
        method=method,
        data=None if body is None else json.dumps(body).encode(),
        headers={"Authorization": f"Bearer {TOKEN}", "Content-Type": "application/json"},
    )
    try:
        with urllib.request.urlopen(request) as response:
            text = response.read().decode()
            return json.loads(text) if text else None
    except urllib.error.HTTPError as error:
        sys.exit(f"{method} {path} failed: {error.code} {error.read().decode()}")


def main():
    data = json.loads((Path(__file__).parent / "vehicle-makes-models.json").read_text(encoding="utf-8"))
    makes = {m["nameEn"].lower(): m for m in call("GET", "/admin/vehicle-makes")}
    created_makes = created_models = 0

    for rank, make in enumerate(data["makes"], start=1):
        existing = makes.get(make["en"].lower())
        if existing is None:
            existing = call("POST", "/admin/vehicle-makes", {"nameEn": make["en"], "nameAr": make["ar"], "sortOrder": rank})
            created_makes += 1
        elif existing["sortOrder"] != rank:
            call("PUT", f"/admin/vehicle-makes/{existing['id']}", {
                "nameEn": existing["nameEn"], "nameAr": existing["nameAr"], "sortOrder": rank, "isActive": existing["isActive"],
            })

        models = {m["nameEn"].lower(): m for m in call("GET", f"/admin/vehicle-models?makeId={existing['id']}")}
        for order, (en, ar) in enumerate(make["models"], start=1):
            model = models.get(en.lower())
            if model is None:
                call("POST", "/admin/vehicle-models", {"makeId": existing["id"], "nameEn": en, "nameAr": ar, "sortOrder": order})
                created_models += 1
            elif model["sortOrder"] != order:
                call("PUT", f"/admin/vehicle-models/{model['id']}", {
                    "makeId": existing["id"], "nameEn": model["nameEn"], "nameAr": model["nameAr"], "sortOrder": order,
                    "isActive": model["isActive"],
                })

    print(f"Done: {created_makes} makes and {created_models} models created; existing ones reused.")


if __name__ == "__main__":
    main()
