import { memo, useEffect, useState } from "react";
import type {
  TemperatureUnit,
  WeatherForecast,
  WeatherLocation,
} from "../../../shared/contracts";
import { buildCarouselSlots } from "../../../shared/carousel";
import { CarouselSlot, useCarouselTick } from "../../components/Carousel";
import { WeatherBackdrop } from "./WeatherBackdrop";
import { getWeatherVisual } from "./weatherCodes";

const round = (value: number) => Math.round(value);

/**
 * Linha de um local: hora local ao vivo, dia e temperatura, com a cena
 * animada refletindo o horario (dia/noite) e o tempo do proprio local.
 */
const WeatherPlaceRow = memo(function WeatherPlaceRow({
  location,
  temperatureUnit,
}: {
  location: WeatherLocation;
  temperatureUnit: TemperatureUnit;
}) {
  const [forecast, setForecast] = useState<WeatherForecast | null>(null);
  const [now, setNow] = useState(() => new Date());

  useEffect(() => {
    let alive = true;
    const load = () => {
      window.electronControl.weather
        .getForecast(location, temperatureUnit)
        .then((value) => {
          if (alive) setForecast(value);
        })
        .catch(() => {
          // Sem clima a linha ainda mostra hora e dia do local.
        });
    };
    load();
    const timer = window.setInterval(load, 30 * 60 * 1000);
    return () => {
      alive = false;
      window.clearInterval(timer);
    };
  }, [location, temperatureUnit]);

  useEffect(() => {
    const timer = window.setInterval(() => setNow(new Date()), 1_000);
    return () => window.clearInterval(timer);
  }, []);

  const timeZone = location.timezone;
  const time = new Intl.DateTimeFormat("pt-BR", {
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    timeZone,
  }).format(now);
  const date = new Intl.DateTimeFormat("pt-BR", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    timeZone,
  }).format(now);

  const visual = forecast
    ? getWeatherVisual(forecast.current.weatherCode)
    : null;
  const today = forecast?.daily[0];
  const displayName = location.label?.trim() || location.name;
  const isDay = forecast?.current.isDay !== false;
  const rowClassName = [
    "weather-place",
    isDay ? "weather-day" : "weather-night",
    visual ? `weather-tone-${visual.tone}` : "",
  ]
    .filter(Boolean)
    .join(" ");

  return (
    <div
      className={rowClassName}
      title={visual ? `${displayName} — ${visual.label}` : displayName}
    >
      {visual && (
        <WeatherBackdrop tone={visual.tone} isDay={isDay} compact />
      )}
      <div className="weather-place-top">
        <div className="weather-place-id">
          <strong className="weather-place-name">{displayName}</strong>
          <span className="weather-place-cond">{visual?.label}</span>
        </div>
        <strong className="weather-place-temp">
          {forecast ? `${round(forecast.current.temperature)}°` : "—"}
        </strong>
      </div>
      <div className="weather-place-bottom">
        <span className="weather-place-time">
          <strong className="weather-place-clock">{time}</strong>
          <span className="weather-place-date">{date}</span>
        </span>
        {today && (
          <span className="weather-place-range">
            ↑{round(today.temperatureMax)}° ↓{round(today.temperatureMin)}°
          </span>
        )}
      </div>
    </div>
  );
});

export const WeatherModule = memo(function WeatherModule({
  location,
  savedLocations,
  temperatureUnit,
  carouselSeconds,
}: {
  location: WeatherLocation;
  savedLocations: WeatherLocation[];
  temperatureUnit: TemperatureUnit;
  carouselSeconds: number;
  onLocationChange: (location: WeatherLocation) => void;
  onConfigure: () => void;
}) {
  const locations = savedLocations.length > 0 ? savedLocations : [location];
  const slots = buildCarouselSlots(
    locations,
    (item) => item.group,
    (item) => item.id,
  );
  const tick = useCarouselTick(
    carouselSeconds,
    slots.some((slot) => slot.items.length > 1),
  );

  return (
    <div className="module-content weather-module">
      <div className="module-heading weather-module-heading">
        <div>
          <span className="eyebrow">CLIMA · HORARIO</span>
          <h2>Ambiente</h2>
        </div>
      </div>

      <div className="module-body weather-list-body">
        {slots.map((slot) =>
          slot.items.length === 1 ? (
            <WeatherPlaceRow
              key={slot.key}
              location={slot.items[0]}
              temperatureUnit={temperatureUnit}
            />
          ) : (
            <CarouselSlot
              key={slot.key}
              className="weather-carousel"
              items={slot.items}
              tick={tick}
              keyOf={(item) => item.id}
              render={(item) => (
                <WeatherPlaceRow
                  location={item}
                  temperatureUnit={temperatureUnit}
                />
              )}
            />
          ),
        )}
      </div>
    </div>
  );
});
