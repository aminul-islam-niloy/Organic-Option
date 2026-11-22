"""Generates realm/organic-option-dev-realm.json (Keycloak 26.4) — same approach as CodePack Studio's build_realm.py.

Run:  python keycloak/realm/build_realm.py
Secrets are environment placeholders resolved by Keycloak at import time (${env.NAME:default}); dev defaults only.
"""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parent
REALM = "organic-option-dev"

APP_ROLES = {
    "customer": "Customer app (buy produce)",
    "farmer": "Farmer app (sell produce, manage shop)",
    "rider": "Rider app (deliver orders)",
    "admin": "Admin app (operations)",
    "super-admin": "Admin app (platform owner: admins, settings, wallet adjustments)",
}


def mapper(name, protocol_mapper, config):
    return {"name": name, "protocol": "openid-connect", "protocolMapper": protocol_mapper, "consentRequired": False,
            "config": {k: str(v).lower() if isinstance(v, bool) else str(v) for k, v in config.items()}}


def token_claims(**extra):
    return {"id.token.claim": False, "access.token.claim": True, "userinfo.token.claim": True, "introspection.token.claim": True, **extra}


def attribute_mapper(attribute, claim):
    return mapper(claim, "oidc-usermodel-attribute-mapper",
                  token_claims(**{"user.attribute": attribute, "claim.name": claim, "jsonType.label": "String", "multivalued": False}))


def profile_attribute(name, validations, edit, required=False):
    attribute = {"name": name, "displayName": "${" + name + "}", "validations": validations,
                 "permissions": {"view": ["admin", "user"], "edit": edit}, "multivalued": False}
    if required:
        attribute["required"] = {"roles": ["user"]}
    return attribute


# Keycloak 24+ drops attributes that are not declared: locale is built in, phone_number is declared here and written by
# the API through the admin API only.
user_profile = {
    "unmanagedAttributePolicy": "ADMIN_EDIT",
    "attributes": [
        profile_attribute("username", {"length": {"min": 3, "max": 255}, "username-prohibited-characters": {}, "up-username-not-idn-homograph": {}}, ["admin"]),
        profile_attribute("email", {"email": {}, "length": {"max": 255}}, ["admin"], required=True),
        profile_attribute("firstName", {"length": {"max": 255}, "person-name-prohibited-characters": {}}, ["admin", "user"], required=True),
        profile_attribute("lastName", {"length": {"max": 255}, "person-name-prohibited-characters": {}}, ["admin", "user"], required=True),
        profile_attribute("phone_number", {"length": {"max": 20}, "pattern": {"pattern": "^\\+?[0-9]{10,15}$", "error-message": "invalidPhone"}}, ["admin"]),
    ],
    "groups": [{"name": "user-metadata", "displayHeader": "User metadata", "displayDescription": "Attributes, which refer to user metadata"}],
}

realm = {
    "realm": REALM, "displayName": "Organic Option", "displayNameHtml": "<b>Organic</b> Option", "enabled": True,
    "sslRequired": "external",
    # Official Keycloak image and built-in themes (no custom theme).
    # Registration goes through the API (POST /api/Authentication/Register); Keycloak sends verify / reset e-mails.
    "registrationAllowed": False, "resetPasswordAllowed": True, "rememberMe": False, "verifyEmail": True,
    "loginWithEmailAllowed": True, "duplicateEmailsAllowed": False, "editUsernameAllowed": False,
    # Lifetimes (seconds): access 15 min, session idle 30 min (apps refresh 5 min before expiry), max 10 h.
    "accessTokenLifespan": 900, "ssoSessionIdleTimeout": 1800, "ssoSessionMaxLifespan": 36000,
    "offlineSessionIdleTimeout": 2592000, "revokeRefreshToken": False,
    "actionTokenGeneratedByUserLifespan": 1800, "actionTokenGeneratedByAdminLifespan": 86400,
    "passwordPolicy": "length(8) and digits(1) and notUsername(undefined) and notEmail(undefined)",
    "bruteForceProtected": True, "permanentLockout": False, "failureFactor": 5, "waitIncrementSeconds": 900,
    "maxFailureWaitSeconds": 900, "minimumQuickLoginWaitSeconds": 60, "quickLoginCheckMilliSeconds": 1000, "maxDeltaTimeSeconds": 43200,
    "requiredActions": [
        {"alias": "UPDATE_PASSWORD", "name": "Update Password", "providerId": "UPDATE_PASSWORD", "enabled": True, "defaultAction": False, "priority": 30, "config": {}},
        {"alias": "VERIFY_EMAIL", "name": "Verify Email", "providerId": "VERIFY_EMAIL", "enabled": True, "defaultAction": False, "priority": 50, "config": {}},
    ],
    # en + bn: the user's locale attribute and token "locale" claim (Keycloak has no built-in Bangla texts; its pages fall back to English).
    "internationalizationEnabled": True, "supportedLocales": ["en", "bn"], "defaultLocale": "en",
    "eventsEnabled": True, "eventsExpiration": 2592000, "eventsListeners": ["jboss-logging"],
    "enabledEventTypes": ["LOGIN", "LOGIN_ERROR", "LOGOUT", "UPDATE_PASSWORD", "RESET_PASSWORD", "VERIFY_EMAIL", "REFRESH_TOKEN_ERROR"],
    "adminEventsEnabled": True, "adminEventsDetailsEnabled": False,
    # Development: Mailtrap sandbox (free, captures mail). Set KC_SMTP_* in the container environment.
    "smtpServer": {"host": "${env.KC_SMTP_HOST:sandbox.smtp.mailtrap.io}", "port": "${env.KC_SMTP_PORT:2525}",
                   "from": "${env.KC_SMTP_FROM:no-reply@organicoption.com.bd}", "fromDisplayName": "Organic Option",
                   "user": "${env.KC_SMTP_USER:}", "password": "${env.KC_SMTP_PASSWORD:}",
                   "replyTo": "", "ssl": "false", "starttls": "${env.KC_SMTP_STARTTLS:true}", "auth": "${env.KC_SMTP_AUTH:true}"},
    "roles": {"realm": [{"name": name, "description": description} for name, description in APP_ROLES.items()]},
    "clientScopes": [
        {"name": "organic-option-api-audience", "description": "Adds aud organic-option-api", "protocol": "openid-connect",
         "attributes": {"include.in.token.scope": "false", "display.on.consent.screen": "false"},
         "protocolMappers": [mapper("organic-option-api audience", "oidc-audience-mapper",
                                    {"included.client.audience": "organic-option-api", "id.token.claim": False, "access.token.claim": True,
                                     "introspection.token.claim": True})]},
        {"name": "organic-option-claims", "description": "Flat roles, locale and phone in the access token", "protocol": "openid-connect",
         "attributes": {"include.in.token.scope": "false", "display.on.consent.screen": "false"},
         "protocolMappers": [
             mapper("roles", "oidc-usermodel-realm-role-mapper", token_claims(**{"claim.name": "roles", "jsonType.label": "String", "multivalued": True})),
             attribute_mapper("locale", "locale"),
             attribute_mapper("phone_number", "phone_number"),
         ]},
    ],
    "clients": [
        # Confidential client used by the API for password / refresh grants (reference: communitrader-api).
        {"clientId": "organic-option-api", "name": "Organic Option API", "enabled": True, "publicClient": False,
         "clientAuthenticatorType": "client-secret", "secret": "${env.ORGANIC_API_CLIENT_SECRET:dev-organic-option-api-secret}",
         "standardFlowEnabled": False, "implicitFlowEnabled": False, "directAccessGrantsEnabled": True, "serviceAccountsEnabled": False,
         "protocol": "openid-connect", "fullScopeAllowed": True,
         "redirectUris": ["http://localhost:4201/*", "http://localhost:4202/*", "http://localhost:4203/*", "http://localhost:4204/*"],
         "attributes": {"use.refresh.tokens": "true", "post.logout.redirect.uris": "+"},
         "defaultClientScopes": ["web-origins", "acr", "basic", "profile", "email", "roles", "organic-option-api-audience", "organic-option-claims"],
         "optionalClientScopes": ["offline_access"]},
        # Service account for the Admin REST API (reference: backend-admin).
        {"clientId": "backend-admin", "name": "Organic Option backend service account", "enabled": True, "publicClient": False,
         "clientAuthenticatorType": "client-secret", "secret": "${env.ORGANIC_BACKEND_ADMIN_SECRET:dev-backend-admin-secret}",
         "standardFlowEnabled": False, "implicitFlowEnabled": False, "directAccessGrantsEnabled": False, "serviceAccountsEnabled": True,
         "protocol": "openid-connect", "defaultClientScopes": ["roles", "basic"], "optionalClientScopes": []},
    ],
    "users": [
        {"username": "service-account-backend-admin", "enabled": True, "serviceAccountClientId": "backend-admin",
         "clientRoles": {"realm-management": ["manage-users", "view-users", "query-users", "view-realm"]}},
        # First super admin (dev only). Change the password at first login.
        {"username": "superadmin@organicoption.local", "email": "superadmin@organicoption.local", "emailVerified": True,
         "firstName": "Super", "lastName": "Admin", "enabled": True, "attributes": {"locale": ["en"]},
         "credentials": [{"type": "password", "value": "${env.ORGANIC_SUPERADMIN_PASSWORD:ChangeMe123}", "temporary": True}],
         "realmRoles": ["super-admin", "admin", "default-roles-" + REALM]},
    ],
    "components": {
        "org.keycloak.userprofile.UserProfileProvider": [
            {"providerId": "declarative-user-profile", "subComponents": {}, "config": {"kc.user.profile.config": [json.dumps(user_profile)]}}
        ]
    },
}

# A realm file that lists clientScopes replaces Keycloak's built-in ones, so they are included from
# keycloak-default-client-scopes.json (exported from Keycloak 26.4). Without "basic" the token would carry no "sub".
builtin = json.loads((ROOT / "keycloak-default-client-scopes.json").read_text(encoding="utf-8"))
realm["clientScopes"] = builtin["clientScopes"] + realm["clientScopes"]
realm["defaultDefaultClientScopes"] = builtin["defaultDefaultClientScopes"]
realm["defaultOptionalClientScopes"] = builtin["defaultOptionalClientScopes"]

out = ROOT / f"{REALM}-realm.json"
out.write_text(json.dumps(realm, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
print("written", out)
