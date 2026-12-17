#!/bin/sh
# Runs TestRun.Run in the test copy and prints its "CI" lines and any errors. Pictures go to <copy>/shots.
# Usage: UNITY=<path to the Unity 6000.5.2f1 program> sh run_test.sh <test copy>
"$UNITY" -batchmode -buildTarget WebGL -projectPath "$1" -executeMethod TestRun.Run -logFile "$1/test.log"
echo "Unity finished with code $?"
grep -E "^CI |error CS|NullRef|MissingRef|Shader error" "$1/test.log"
