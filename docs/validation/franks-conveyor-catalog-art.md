# Frank’s Conveyor catalog art

The forest dressing uses the Low Res live and dead models from Pizza Doggy’s [Retro Tree Pack v1.0](https://pizzadoggy.itch.io/retro-tree-pack). Use a separately acquired copy registered in the team’s local asset catalog. From the project root, run:

```sh
python3 tools/install-conveyor-trees.py /path/to/output/itch-assets/catalog.json
```

Unity imports the models from the ignored local Resources directory. Play Mode and builds use the originals when the local pack is absent. Install the pack in the release checkout before generating a build with the Pizza Doggy forest. Keep the files in a local licensed copy and use rendered screenshots for review.
