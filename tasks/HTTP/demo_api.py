"""Локальный учебный API. Записи хранятся до остановки сервера."""

import json
from http.server import BaseHTTPRequestHandler, HTTPServer


class EmployeeAPI(BaseHTTPRequestHandler):
    """Эмулирует два маршрута API сотрудников для запросов из Postman."""

    # HTTPServer создаёт обработчик на соединение. Список общий для всех обработчиков.
    employees = []

    def respond(self, code, payload):
        """Отправляет JSON-ответ с длиной тела в байтах UTF-8."""
        body = json.dumps(payload).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        """Возвращает список сотрудников, созданных в текущем сеансе сервера."""
        if self.path != "/api/v1/employees":
            self.respond(404, {"status": "error", "message": "Unknown endpoint"})
            return
        self.respond(200, {"status": "success", "data": self.employees})

    def do_POST(self):
        """Проверяет JSON и добавляет сотрудника после полной валидации."""
        if self.path != "/api/v1/create":
            self.respond(404, {"status": "error", "message": "Unknown endpoint"})
            return
        # MIME-парсер принимает и application/json с параметром charset.
        if self.headers.get_content_type() != "application/json":
            self.respond(415, {"status": "error", "message": "Expected application/json"})
            return

        try:
            # Проверяем размер до чтения тела, чтобы ограничить объём данных.
            length = int(self.headers.get("Content-Length", "0"))
            if not 0 < length <= 4096:
                raise ValueError("Invalid request length")
            data = json.loads(self.rfile.read(length))
            if not isinstance(data, dict):
                raise ValueError("Expected an object")
            name, salary, age = data["name"], data["salary"], data["age"]
            if not isinstance(name, str) or not name.strip():
                raise ValueError("Invalid name")
            # bool наследуется от int, поэтому здесь проверяется точный тип.
            if type(salary) is not int or salary < 0 or type(age) is not int or age <= 0:
                raise ValueError("Invalid salary or age")
        except (ValueError, KeyError):
            self.respond(400, {"status": "error", "message": "Invalid employee data"})
            return

        # HTTPServer обрабатывает запросы последовательно. Список поддерживает только добавление,
        # поэтому следующий идентификатор можно вычислить по длине списка.
        employee = {
            "id": len(self.employees) + 1,
            "name": name.strip(),
            "salary": salary,
            "age": age,
        }
        self.employees.append(employee)
        self.respond(201, {"status": "success", "data": employee})


if __name__ == "__main__":
    # Учебный API принимает подключения только с локального компьютера.
    address = ("127.0.0.1", 8765)
    with HTTPServer(address, EmployeeAPI) as server:
        print(f"Listening at http://{address[0]}:{address[1]}", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
