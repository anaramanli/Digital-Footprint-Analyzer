import re
import json
import time
from typing import List
from dataclasses import dataclass, asdict
from datetime import datetime, timezone
from selenium import webdriver
from selenium.webdriver.common.by import By
from selenium.webdriver.support.ui import WebDriverWait
from selenium.webdriver.support import expected_conditions as EC
from selenium.webdriver.chrome.options import Options
import httpx

@dataclass
class PhoneResult:
    platform: str
    username: str
    url: str
    bio: str
    phones: List[str]
    found_at: str

class AdvancedPhoneScraper:
    def __init__(self, phone_number: str, country_code: str = ""):
        self.search_phone = phone_number
        self.country_code = country_code
        self.normalized_phone = self._normalize_phone(phone_number)
        self.results: List[PhoneResult] = []
    
    def _normalize_phone(self, phone: str) -> str:
        return re.sub(r'[^\d+\-\s]', '', phone)
    
    def _extract_phones(self, text: str) -> List[str]:
        """Extract phone numbers from text"""
        if not text:
            return []
        
        patterns = [
            r'\+?[0-9]{1,3}[-.\s]?[0-9]{1,4}[-.\s]?[0-9]{1,4}[-.\s]?[0-9]{1,9}',
            r'[0-9]{3}[-.\s][0-9]{3}[-.\s][0-9]{4}',
        ]
        
        phones = []
        for pattern in patterns:
            matches = re.findall(pattern, text)
            phones.extend(matches)
        
        return list(set(phones))
    
    def scrape_instagram_selenium(self, username: str):
        """Scrape Instagram using Selenium"""
        try:
            print(f"Scraping Instagram @{username}")
            
            chrome_options = Options()
            chrome_options.add_argument("--headless")
            chrome_options.add_argument("--no-sandbox")
            chrome_options.add_argument("--disable-dev-shm-usage")
            chrome_options.add_argument("--disable-blink-features=AutomationControlled")
            chrome_options.add_argument("user-agent=Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36")
            
            driver = webdriver.Chrome(options=chrome_options)
            url = f"https://www.instagram.com/{username}/"
            driver.get(url)
            
            # Bio'yu bulmaya çalış
            time.sleep(3)
            
            bio_elements = driver.find_elements(By.XPATH, "//*[contains(text(), '📲') or contains(text(), '📍') or contains(text(), '+')]")
            
            page_source = driver.page_source
            
            # JSON data'sından bio çıkar
            bio_match = re.search(r'"biography":"([^"]*)"', page_source)
            bio = ""
            
            if bio_match:
                bio = bio_match.group(1)
                # Escaped characters'ı decode et
                bio = bytes(bio, "utf-8").decode("unicode_escape")
            
            print(f"Bio: {bio}")
            
            phones = self._extract_phones(bio)
            
            if self.search_phone in bio or self.normalized_phone in bio or phones:
                result = PhoneResult(
                    platform="Instagram",
                    username=username,
                    url=url,
                    bio=bio,
                    phones=phones if phones else [self.search_phone],
                    found_at=datetime.now(timezone.utc).isoformat()
                )
                self.results.append(result)
                print(f"✓ Found! Phones: {phones}")
            
            driver.quit()
        except Exception as e:
            print(f"Instagram scrape error: {e}")
    
    def scrape_tiktok_selenium(self, username: str):
        """Scrape TikTok using Selenium"""
        try:
            print(f"Scraping TikTok @{username}")
            
            chrome_options = Options()
            chrome_options.add_argument("--headless")
            chrome_options.add_argument("--no-sandbox")
            chrome_options.add_argument("--disable-dev-shm-usage")
            
            driver = webdriver.Chrome(options=chrome_options)
            url = f"https://www.tiktok.com/@{username}"
            driver.get(url)
            
            time.sleep(3)
            page_source = driver.page_source
            
            # Bio çıkar
            bio_match = re.search(r'"signature":"([^"]*)"', page_source)
            bio = ""
            
            if bio_match:
                bio = bio_match.group(1)
            
            print(f"Bio: {bio}")
            phones = self._extract_phones(bio)
            
            if self.search_phone in bio or self.normalized_phone in bio or phones:
                result = PhoneResult(
                    platform="TikTok",
                    username=username,
                    url=url,
                    bio=bio,
                    phones=phones if phones else [self.search_phone],
                    found_at=datetime.now(timezone.utc).isoformat()
                )
                self.results.append(result)
                print(f"✓ Found! Phones: {phones}")
            
            driver.quit()
        except Exception as e:
            print(f"TikTok scrape error: {e}")

def main(phone: str, country_code: str = ""):
    scraper = AdvancedPhoneScraper(phone, country_code)
    
    # Sadece debug output için (stderr'e gidecek)
    import sys
    print(f"DEBUG: Searching for phone: {phone}", file=sys.stderr)
    
    # Google Search ile Instagram profillerini bul
    usernames = search_instagram_profiles(phone)
    print(f"DEBUG: Found {len(usernames)} Instagram profiles", file=sys.stderr)
    
    # Her profile'ı scrape et
    for username in usernames[:5]:
        print(f"DEBUG: Checking @{username}...", file=sys.stderr)
        scraper.scrape_instagram_selenium(username)
    
    # TikTok
    tiktok_usernames = search_tiktok_profiles(phone)
    print(f"DEBUG: Found {len(tiktok_usernames)} TikTok profiles", file=sys.stderr)
    
    for username in tiktok_usernames[:3]:
        print(f"DEBUG: Checking TikTok @{username}...", file=sys.stderr)
        scraper.scrape_tiktok_selenium(username)
    
    # JSON output ONLY (stdout'a)
    output = {
        "phone_number": phone,
        "country_code": country_code,
        "total_found": len(scraper.results),
        "results": [asdict(r) for r in scraper.results],
        "timestamp": datetime.now(timezone.utc).isoformat()
    }
    
    return output

def search_instagram_profiles(phone: str) -> List[str]:
    """Search Instagram for profiles mentioning phone number"""
    try:
        import httpx
        
        with httpx.Client() as client:
            search_query = f'site:instagram.com "{phone}"'
            url = f"https://www.google.com/search?q={search_query}"
            
            response = client.get(url, follow_redirects=True)
            
            # Instagram profil URL'lerini çıkar
            pattern = r'https://www\.instagram\.com/([a-zA-Z0-9._-]+)/?'
            matches = re.findall(pattern, response.text)
            
            return list(set(matches))[:5]
    except Exception as e:
        print(f"Instagram search error: {e}")
        return []

def search_tiktok_profiles(phone: str) -> List[str]:
    """Search TikTok for profiles mentioning phone number"""
    try:
        import httpx
        
        with httpx.Client() as client:
            search_query = f'site:tiktok.com "{phone}"'
            url = f"https://www.google.com/search?q={search_query}"
            
            response = client.get(url, follow_redirects=True)
            
            # TikTok profil URL'lerini çıkar
            pattern = r'https://www\.tiktok\.com/@([a-zA-Z0-9._-]+)'
            matches = re.findall(pattern, response.text)
            
            return list(set(matches))[:3]
    except Exception as e:
        print(f"TikTok search error: {e}")
        return []
    
    output = {
        "phone_number": phone,
        "country_code": country_code,
        "total_found": len(scraper.results),
        "results": [asdict(r) for r in scraper.results],
        "timestamp": datetime.now(timezone.utc).isoformat()
    }
    
    return output

if __name__ == "__main__":
    import sys
    
    if len(sys.argv) < 2:
        print("Usage: python advanced_phone_scraper.py <phone_number> [country_code]")
        sys.exit(1)
    
    phone = sys.argv[1]
    country_code = sys.argv[2] if len(sys.argv) > 2 else ""
    
    result = main(phone, country_code)
    # JSON output (C#'ta parse edilmesi için)
    print(json.dumps(result, indent=2))