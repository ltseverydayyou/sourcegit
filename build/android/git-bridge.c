#include <errno.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/socket.h>
#include <sys/un.h>
#include <unistd.h>

static int write_all(int fd, const char *data, size_t count)
{
    while (count != 0) {
        ssize_t size = write(fd, data, count);
        if (size == -1 && errno == EINTR)
            continue;
        if (size <= 0)
            return -1;
        data += size;
        count -= (size_t)size;
    }
    return 0;
}

int main(int argc, char **argv)
{
    const char *path = getenv("SOURCEGIT_SOCKET");
    struct sockaddr_un address = { .sun_family = AF_UNIX };
    if (path == NULL || strlen(path) >= sizeof(address.sun_path) || argc < 2)
        return 1;

    const char *action = "ask";
    const char *input = argv[1];
    char *absolute = NULL;
    if (argc == 3 && (strcmp(argv[1], "--core-editor") == 0 ||
                      strcmp(argv[1], "--rebase-todo-editor") == 0 ||
                      strcmp(argv[1], "--rebase-message-editor") == 0)) {
        action = argv[1];
        absolute = realpath(argv[2], NULL);
        if (absolute == NULL)
            return 1;
        input = absolute;
    }

    strcpy(address.sun_path, path);
    int fd = socket(AF_UNIX, SOCK_STREAM | SOCK_CLOEXEC, 0);
    if (fd < 0 || connect(fd, (struct sockaddr *)&address, sizeof(address)) < 0)
        return 1;

    if (write_all(fd, action, strlen(action)) < 0 ||
        write_all(fd, "\n", 1) < 0 ||
        write_all(fd, input, strlen(input)) < 0 ||
        shutdown(fd, SHUT_WR) < 0)
        return 1;

    free(absolute);
    char status = 0;
    if (read(fd, &status, 1) != 1 || status != '0')
        return 1;

    if (strcmp(action, "ask") == 0) {
        char buffer[2048];
        ssize_t count;
        while ((count = read(fd, buffer, sizeof(buffer))) > 0) {
            if (write_all(STDOUT_FILENO, buffer, (size_t)count) < 0)
                return 1;
        }
        if (count < 0 || write_all(STDOUT_FILENO, "\n", 1) < 0)
            return 1;
    }

    close(fd);
    return 0;
}
