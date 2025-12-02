FROM python:3.13-slim

RUN pip install --no-cache-dir httpx trio

WORKDIR /app
COPY advanced_phone_scraper.py .

ENTRYPOINT ["python", "advanced_phone_scraper.py"]