#!/bin/bash
set -u

APP_NAME="Limit Testing"
EXECUTABLE="LimitTesting"
BUNDLE_IDS=("dev.bocyej.limittesting" "app.limittesting.mac")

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

for bundle_id in "${BUNDLE_IDS[@]}"; do
    if defaults read "$bundle_id" > /dev/null 2>&1; then
        defaults delete "$bundle_id" > /dev/null 2>&1 && echo "Removed settings"
    fi
    rm -f "$HOME/Library/Preferences/${bundle_id}.plist"
    rm -rf "$HOME/Library/Caches/${bundle_id}" \
           "$HOME/Library/HTTPStorages/${bundle_id}" \
           "$HOME/Library/Saved Application State/${bundle_id}.savedState"
done

echo
echo "${APP_NAME} is uninstalled."
echo "If you added it to System Settings > General > Login Items, remove it there too."
