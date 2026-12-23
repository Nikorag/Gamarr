"""Gamarr's FlareSolverr: stock FlareSolverr plus phone emulation.

A request with "emulateMobile": true loads its page in Chrome emulating an Android phone: User-Agent, client hints
(Sec-CH-UA-Mobile: ?1), screen size and touch. Some sites only let phones download as guests (RomsFun's "Restricted PC"
ROMs), and FlareSolverr itself can't change its User-Agent. A plain desktop User-Agent swap is spotted by Cloudflare;
full phone emulation is not.

Stock FlareSolverr ignores the extra field, so clients can always send it. This launcher wraps one FlareSolverr
function and then starts FlareSolverr as usual; it fails at startup if that function is no longer there.
"""
import logging
import re
import runpy

import flaresolverr_service
import utils

HOOK = "_evil_logic"
DEVICE = {"model": "Pixel 9", "android": "15", "width": 412, "height": 915, "scale": 2.625}

if not callable(getattr(flaresolverr_service, HOOK, None)):
    raise SystemExit(f"gamarr_mobile: flaresolverr_service.{HOOK} not found; this FlareSolverr version is not supported.")

_original = getattr(flaresolverr_service, HOOK)


def _mobile_user_agent(driver) -> tuple:
    # Read (and let FlareSolverr cache) the desktop User-Agent before any emulation is switched on.
    desktop = utils.get_user_agent(driver)
    match = re.search(r"Chrome/([\d.]+)", desktop)
    version = match.group(1) if match else "131.0.0.0"
    major = version.split(".")[0]
    user_agent = (f"Mozilla/5.0 (Linux; Android {DEVICE['android']}; {DEVICE['model']}) AppleWebKit/537.36 "
                  f"(KHTML, like Gecko) Chrome/{major}.0.0.0 Mobile Safari/537.36")
    metadata = {
        "platform": "Android",
        "platformVersion": DEVICE["android"] + ".0.0",
        "architecture": "",
        "model": DEVICE["model"],
        "mobile": True,
        "brands": [
            {"brand": "Chromium", "version": major},
            {"brand": "Google Chrome", "version": major},
            {"brand": "Not.A/Brand", "version": "99"},
        ],
        "fullVersion": version,
    }
    return user_agent, metadata


def _emulate(driver, mobile: bool):
    if mobile:
        user_agent, metadata = _mobile_user_agent(driver)
        driver.execute_cdp_cmd("Emulation.setUserAgentOverride",
                               {"userAgent": user_agent, "platform": "Linux armv8l", "userAgentMetadata": metadata})
        driver.execute_cdp_cmd("Emulation.setDeviceMetricsOverride",
                               {"width": DEVICE["width"], "height": DEVICE["height"],
                                "deviceScaleFactor": DEVICE["scale"], "mobile": True})
        driver.execute_cdp_cmd("Emulation.setTouchEmulationEnabled", {"enabled": True, "maxTouchPoints": 5})
        driver.gamarr_mobile_user_agent = user_agent
        return user_agent

    # A session's browser keeps its emulation, so a desktop request on it switches it back off.
    if getattr(driver, "gamarr_mobile_user_agent", None):
        driver.execute_cdp_cmd("Emulation.setUserAgentOverride", {"userAgent": ""})
        driver.execute_cdp_cmd("Emulation.clearDeviceMetricsOverride", {})
        driver.execute_cdp_cmd("Emulation.setTouchEmulationEnabled", {"enabled": False})
        driver.gamarr_mobile_user_agent = None
    return None


def _evil_logic(req, driver, method):
    mobile = bool(getattr(req, "emulateMobile", False))
    user_agent = _emulate(driver, mobile)
    if mobile:
        logging.info("Emulating a phone (%s)", user_agent)

    res = _original(req, driver, method)

    # Report the User-Agent the page actually saw.
    if user_agent and getattr(res, "result", None) is not None:
        res.result.userAgent = user_agent
    return res


setattr(flaresolverr_service, HOOK, _evil_logic)
runpy.run_path("/app/flaresolverr.py", run_name="__main__")
