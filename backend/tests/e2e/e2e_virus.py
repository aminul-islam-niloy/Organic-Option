"""PDF certificates and the virus scanner (BR-126, SEC-005) against a real ClamAV.

Needs: a running clamd on port 3310 (docs/10-server.md, "Virus scanner") and an API that uses it:
  ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5011 VirusScan__Host=127.0.0.1 VirusScan__Required=true Database__MigrateOnStartup=false \
  dotnet run --no-build --no-launch-profile --project src/Api/OrganicOption.WebApi
Run:   OO_API=http://localhost:5011/api python backend/tests/e2e/e2e_virus.py "D:/Web Application/keycloak/.env" [down]
With "down" (scanner stopped) it checks that no PDF is taken without an answer of the scanner. The "virus" is the harmless EICAR test text;
it is put together in memory and never written to this disk.
"""
from e2e_common import *

A = admin_login()
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
EICAR = b"X5O!P%@AP[4\\PZX54(P^)7CC)7}$" + b"EICAR-STANDARD-ANTIVIRUS-" + b"TEST-FILE!$H+H*"


def pdf(inside=b"", extra=b""):
    return b"%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R " + extra + b" >>\nendobj\n2 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n" + inside + b"\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n"


def send(cert, data, name="paper.pdf", kind="application/pdf", expect=200):
    line = "----live" + uuid.uuid4().hex
    raw = f'--{line}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: {kind}\r\n\r\n'.encode() + data + f"\r\n--{line}--\r\n".encode()
    return call("POST", f"FarmerCertificate/UploadFile/{cert}", raw=raw, content_type=f"multipart/form-data; boundary={line}", token=F, expect=expect)


shop = None
try:
    F, shop = approved_farmer(A, "Virus", 22.36, 91.17)
    cert = call("POST", "FarmerCertificate/Save", {"productId": product(F, veg, "Virus Tomato"), "title": "Organic certificate", "issuer": "Test office", "number": f"V-{stamp}"}, token=F)
    text = lambda r: r.get("errorMessage") or r.get("message") or str(r)[:200] if isinstance(r, dict) else str(r)[:200]
    if "down" in sys.argv:
        check("scanner does not answer: no PDF is taken", True, text(send(cert, pdf(), expect=(400, 409, 422, 503))))
        check("a picture still works", bool(send(cert, signature_png(), "paper.png", "image/png")))
    else:
        check("a clean PDF is taken", str(send(cert, pdf())).endswith(".pdf"))
        check("the test virus is refused", True, text(send(cert, pdf(EICAR), expect=(400, 409, 422))))
        check("a PDF with a program inside is refused", True, text(send(cert, pdf(extra=b"/OpenAction << /S /JavaScript /JS (app.alert(1)) >>"), expect=(400, 409, 422))))
        big = pdf(b"3 0 obj\n<< /Length 6000000 >>\nstream\n" + b"0123456789" * 600000 + b"\nendstream\nendobj\n")
        check("a clean PDF of 6 MB is taken", str(send(cert, big)).endswith(".pdf"), f"{len(big):,} bytes")
        check("the test virus behind 6 MB is refused", True, text(send(cert, big + EICAR, expect=(400, 409, 422))))
        check("the last clean file is still there", sql(f"""select "FileUrl" like '%.pdf' from catalog."Certificates" where "Id"='{cert}'""") == "t")
finally:
    if shop: call("POST", "AdminShop/SetStatus", {"shopId": shop, "status": "suspended", "reason": "Test shop"}, token=A)
print("PASSED")
