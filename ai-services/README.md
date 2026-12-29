# Reading and hints service

Reads uploaded documents and holds the learning experiment. It runs only in a sealed container and never decides anything.

- `zubeclaim_ai/` the service: `app.py` (addresses), `reader.py` (one document, in its own limited process), `fields.py` (finds values), `scoring.py`
- `training/` made-up data and documents, the rules in Python, training and evaluation. Never part of the running service
- `models/` the learned numbers as plain JSON, and the evaluation report
- `contract/` cases that both the C# rules and the Python rules must answer the same way

Commands, from the project folder: `scripts/ai-service.sh start | stop | test | evaluate | demo-documents`.
