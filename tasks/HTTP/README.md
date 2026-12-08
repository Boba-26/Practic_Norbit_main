# HTTP-запросы в Postman

## Курсы валют Банка России

`GET https://www.cbr.ru/scripts/XML_daily.asp?date_req=14/01/2025` вернул `200 OK` и XML с датой `14.01.2025`. В ответе курс австралийского доллара составил 62,9909 ₽ за 1 AUD. [Скриншот запроса и ответа](screenshots/01-cbr-get.jpg)

## Создание и получение списка сотрудников

При проверке исходного Dummy REST API запросы `GET /api/v1/employees` и `POST /api/v1/create` перенаправлялись на страницу хостинга «Account Suspended». Postman показал `200 OK` для итоговой HTML-страницы. Создание записей и получение списка на исходном сервисе подтвердить не удалось. [GET](screenshots/02-dummy-get.jpg) · [POST](screenshots/03-dummy-post.jpg)

Для демонстрации обоих действий использован локальный учебный API с теми же маршрутами. Запросы отправлены из Postman.

| Запрос | Результат | Скриншот |
| --- | --- | --- |
| `POST /api/v1/create` | `201 Created`, Demo Employee A, ID `1` | [Запрос и ответ](screenshots/04-local-post-a.jpg) |
| `POST /api/v1/create` | `201 Created`, Demo Employee B, ID `2` | [Запрос и ответ](screenshots/05-local-post-b.jpg) |
| `GET /api/v1/employees` | `200 OK`, JSON с обеими созданными записями | [Запрос и ответ](screenshots/06-local-get.jpg) |

## Повторный запуск

Из корня репозитория запустите учебный API на Python 3.

```powershell
python tasks/HTTP/demo_api.py
```

В рабочей области Postman импортируйте [коллекцию](HTTP.postman_collection.json). В папке «Локальный учебный API» последовательно отправьте два POST-запроса, затем GET. Записи хранятся в памяти и сбрасываются при перезапуске сервера.

В клиенте Postman без входа можно вставить команды по одной в поле URL и нажать **Send**.

```bash
curl --request POST 'http://127.0.0.1:8765/api/v1/create' --header 'Content-Type: application/json' --data '{"name":"Demo Employee A","salary":65000,"age":29}'
curl --request POST 'http://127.0.0.1:8765/api/v1/create' --header 'Content-Type: application/json' --data '{"name":"Demo Employee B","salary":72000,"age":34}'
curl 'http://127.0.0.1:8765/api/v1/employees'
```
