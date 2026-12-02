#include <cstdint>
#ifdef _WIN32
#define JOLLY_EXPORT __declspec(dllexport)
#else
#define JOLLY_EXPORT __attribute__((visibility("default")))
#endif
extern "C" JOLLY_EXPORT void jolly_increment(std::uint32_t* data, std::int32_t length)
{
    if (!data || length <= 0)
    {
        return;
    }
    for (std::int32_t i = 0; i < length; ++i)
    {
        ++data[i];
    }
}
