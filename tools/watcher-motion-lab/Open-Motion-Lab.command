#!/bin/zsh
cd -- "$(dirname "$0")"
if curl --silent --fail http://127.0.0.1:8766/api/status >/dev/null; then
  open http://127.0.0.1:8766
else
  (sleep 1; open http://127.0.0.1:8766) &
  python3 server.py
fi
