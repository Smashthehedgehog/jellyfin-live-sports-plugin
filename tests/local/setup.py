"""Finishes Jellyfin's first-run wizard on a throwaway server, creating the user tester / tester."""
import json
import sys
import time
import urllib.request

BASE = sys.argv[1]


def call(path, body=None):
    request = urllib.request.Request(BASE + path, None if body is None else json.dumps(body).encode(), {'Content-Type': 'application/json'})
    with urllib.request.urlopen(request, timeout=10) as response:
        return response.read()


for _ in range(90):
    try:
        info = json.loads(call('/System/Info/Public'))
        # While loading, Jellyfin already answers here, but without this field.
        if 'StartupWizardCompleted' in info:
            break
    except (OSError, ValueError):
        pass
    time.sleep(2)
else:
    sys.exit('Jellyfin did not start. Look at its log.')

if not info['StartupWizardCompleted']:
    call('/Startup/User')
    call('/Startup/Configuration', {'UICulture': 'en-US', 'MetadataCountryCode': 'US', 'PreferredMetadataLanguage': 'en'})
    call('/Startup/User', {'Name': 'tester', 'Password': 'tester'})
    call('/Startup/Complete', {})
print(f"Jellyfin {info['Version']} is ready. Sign in as tester / tester.")
