#!/bin/bash
set -u

APP_NAME="Limit Testing"
EXECUTABLE="LimitTesting"
BUNDLE_ID="app.limittesting.mac"

echo "This removes ${APP_NAME} and its settings from this Mac."
echo "Your Claude, ChatGPT, Gemini and Copilot sign-ins are not touched."
read -r -p "Continue? [y/N] " answer
case "$answer" in
    [yY]*) ;;
    *) echo "Nothing was removed."; exit 0 ;;
esac

if pkill -x "$EXECUTABLE" > /dev/null 2>&1; then
    echo "Quit ${APP_NAME}"
    sleep 1
fi

for dir in "/Applications" "$HOME/Applications"; do
    if [[ -d "$dir/${APP_NAME}.app" ]]; then
        rm -rf "$dir/${APP_NAME}.app" && echo "Removed $dir/${APP_NAME}.app"
    fi
done

if defaults read "$BUNDLE_ID" > /dev/null 2>&1; then
    defaults delete "$BUNDLE_ID" > /dev/null 2>&1 && echo "Removed settings"
fi
rm -f "$HOME/Library/Preferences/${BUNDLE_ID}.plist"
rm -rf "$HOME/Library/Caches/${BUNDLE_ID}" \
       "$HOME/Library/HTTPStorages/${BUNDLE_ID}" \
       "$HOME/Library/Saved Application State/${BUNDLE_ID}.savedState"

echo
echo "${APP_NAME} is uninstalled."
echo "If you added it to System Settings > General > Login Items, remove it there too."
